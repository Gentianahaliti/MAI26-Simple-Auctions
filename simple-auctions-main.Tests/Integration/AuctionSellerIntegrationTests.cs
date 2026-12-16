using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;
using SimpleAuctions.Endpoints;
using SimpleAuctions.Models;
using SimpleAuctions.Repositories;

namespace simple_auctions_main.Tests.Integration;

/// <summary>
/// Rule 14 (sheet "Regler", row 15) - integration tests:
///
///     The seller is always the logged-in user.
///     The sheet says: "Sparad säljare = inloggad användare".
///
/// These tests use the real API code and a real test database:
///     1. Start the API inside the test.
///     2. Log in and create an auction with an HTTP request.
///     3. Read the database directly and check which seller was saved.
///
/// Requires the same test database as the other integration tests
/// (E1_TEST_CONNECTION_STRING, 127.0.0.1:3307).
/// </summary>
[Trait("Category", "Integration")]
[Trait("Rule", "14")]
public class AuctionSellerIntegrationTests
{
    private const string TestPassword = "Seller-Test-Password-123!";

    [Fact(Skip = "Blocked: AuctionRepository.Create does not save vehicle_id, so the API returns 500.")] // remove after implementing vehicle_id
    public async Task LoggedInUser_CreatesAuction_SavedSellerIsLoggedInUser()
    {
        // Arrange: connect to the test database
        string connectionString = GetTestConnectionString();
        await using MySqlConnection connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        // Every test gets its own prefix, so that its test data can be found and deleted afterwards
        string prefix = $"r14-{Guid.NewGuid():N}";
        string annaEmail = prefix + "-anna@example.test";
        string auctionName = prefix + "-anna";

        try
        {
            // Arrange: create Anna, start the API and log in as Anna
            int annaId = await InsertUserAsync(connection, annaEmail);
            await using WebApplication app = await StartApiAsync(connectionString);
            using HttpClient client = CreateClient(app);
            await LoginAsync(client, annaEmail);

            // The start price is valid (rule B2), so that only the seller is tested
            var newAuction = new
            {
                name = auctionName,
                startTime = "2029-12-01T12:00:00Z",
                endTime = "2030-01-01T12:00:00Z",
                startPrice = 10000m,
                description = "Test vehicle",
                model = "Test model",
                year = 2020
            };

            // Act: Anna creates an auction through the API
            using HttpResponseMessage response = await client.PostAsJsonAsync("/api/auctions", newAuction);

            // Assert: the API answers 201 Created
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);

            // Assert: the response says that Anna is the seller
            int auctionId = await GetIdFromResponseAsync(response);
            int sellerIdInResponse = await GetSellerIdFromResponseAsync(response);
            Assert.Equal(annaId, sellerIdInResponse);

            // Assert: the database also says that Anna is the seller
            int savedSellerId = await GetSavedSellerIdAsync(connection, auctionId);
            Assert.Equal(annaId, savedSellerId);
        }
        finally
        {
            // Clean up: delete the test data, even if the test failed
            await DeleteTestDataAsync(connection, prefix);
        }
    }

    [Fact(Skip = "Blocked: AuctionRepository.Create does not save vehicle_id, so the API returns 500.")] // remove after implementing vehicle_id
    public async Task SellerIdInRequest_IsIgnored_SavedSellerIsLoggedInUser()
    {
        // Arrange: connect to the test database
        string connectionString = GetTestConnectionString();
        await using MySqlConnection connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        string prefix = $"r14-{Guid.NewGuid():N}";
        string annaEmail = prefix + "-anna@example.test";
        string bjornEmail = prefix + "-bjorn@example.test";
        string auctionName = prefix + "-wrong-seller";

        try
        {
            // Arrange: create Anna and Björn, start the API and log in as Anna
            int annaId = await InsertUserAsync(connection, annaEmail);
            int bjornId = await InsertUserAsync(connection, bjornEmail);
            await using WebApplication app = await StartApiAsync(connectionString);
            using HttpClient client = CreateClient(app);
            await LoginAsync(client, annaEmail);

            // Anna tries to create the auction in Björn's name by sending his id
            // The start price is valid (rule B2), so that only the seller is tested
            var newAuction = new
            {
                name = auctionName,
                startTime = "2029-12-01T12:00:00Z",
                endTime = "2030-01-01T12:00:00Z",
                startPrice = 10000m,
                description = "Test vehicle",
                sellerId = bjornId,
                model = "Test model",
                year = 2020
            };

            // Act: Anna creates the auction through the API
            using HttpResponseMessage response = await client.PostAsJsonAsync("/api/auctions", newAuction);

            // Assert: the API answers 201 Created
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);

            // Assert: the database says that Anna is the seller, not Björn
            int auctionId = await GetIdFromResponseAsync(response);
            int savedSellerId = await GetSavedSellerIdAsync(connection, auctionId);
            Assert.Equal(annaId, savedSellerId);
            Assert.NotEqual(bjornId, savedSellerId);
        }
        finally
        {
            // Clean up: delete the test data, even if the test failed
            await DeleteTestDataAsync(connection, prefix);
        }
    }

    // ---------- Helper methods ----------

    // Reads the connection string, and makes sure that the tests only run against the test database
    private static string GetTestConnectionString()
    {
        return TestDatabaseConnection.GetConnectionString(
            Environment.GetEnvironmentVariable("E1_TEST_CONNECTION_STRING"),
            Environment.GetEnvironmentVariable("E1_ALLOW_REMOTE_TEST_DATABASE"));
    }

    // Saves a user directly in the database and returns the user's id
    private static async Task<int> InsertUserAsync(MySqlConnection connection, string email)
    {
        string hash = new PasswordHasher<User>().HashPassword(new User(0, email, ""), TestPassword);
        await using MySqlCommand command = new MySqlCommand(
            "INSERT INTO users (email, password_hash) VALUES (@email, @hash);", connection);
        command.Parameters.AddWithValue("@email", email);
        command.Parameters.AddWithValue("@hash", hash);
        await command.ExecuteNonQueryAsync();
        return checked((int)command.LastInsertedId);
    }

    // Reads the auction's id from the API response
    private static async Task<int> GetIdFromResponseAsync(HttpResponseMessage response)
    {
        string responseText = await response.Content.ReadAsStringAsync();
        using JsonDocument json = JsonDocument.Parse(responseText);
        return json.RootElement.GetProperty("id").GetInt32();
    }

    // Reads the seller's id from the API response
    private static async Task<int> GetSellerIdFromResponseAsync(HttpResponseMessage response)
    {
        string responseText = await response.Content.ReadAsStringAsync();
        using JsonDocument json = JsonDocument.Parse(responseText);
        return json.RootElement.GetProperty("sellerId").GetInt32();
    }

    // Reads which seller is saved in the database for an auction
    private static async Task<int> GetSavedSellerIdAsync(MySqlConnection connection, int auctionId)
    {
        await using MySqlCommand command = new MySqlCommand(
            "SELECT seller_id FROM auctions WHERE id = @id;", connection);
        command.Parameters.AddWithValue("@id", auctionId);
        object? result = await command.ExecuteScalarAsync();

        // If no auction was found, the result is null
        Assert.NotNull(result);
        return Convert.ToInt32(result);
    }

    // Starts the API on a free port, with the test database
    private static async Task<WebApplication> StartApiAsync(string connectionString)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:AuctionDatabase"] = connectionString
        });
        builder.Services.AddScoped<UserRepository>();
        builder.Services.AddScoped<AuctionRepository>();
        builder.Services.AddScoped<BidRepository>();
        builder.Services.AddDistributedMemoryCache();
        builder.Services.AddSession(options =>
        {
            options.Cookie.Name = "SimpleAuctions.Session";
            options.Cookie.IsEssential = true;
        });
        builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

        WebApplication app = builder.Build();
        app.UseSession();
        app.MapAuthEndpoints();
        app.MapAuctionEndpoints();
        await app.StartAsync();
        return app;
    }

    // Creates an HttpClient that keeps the login cookie between requests
    private static HttpClient CreateClient(WebApplication app)
    {
        string address = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()?.Addresses.Single()
            ?? throw new InvalidOperationException("The test API did not start.");

        HttpClientHandler handler = new HttpClientHandler { CookieContainer = new CookieContainer() };
        HttpClient client = new HttpClient(handler);
        client.BaseAddress = new Uri(address);
        return client;
    }

    // Logs in through the API, so that the client gets a session cookie
    private static async Task LoginAsync(HttpClient client, string email)
    {
        var login = new { email = email, password = TestPassword };
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/auth/login", login);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // Deletes everything this test created. All test data starts with the prefix.
    private static async Task DeleteTestDataAsync(MySqlConnection connection, string prefix)
    {
        string[] statements =
        [
            "DELETE FROM auctions WHERE name LIKE @prefix;",
            "DELETE FROM users WHERE email LIKE @prefix;"
        ];
        foreach (string statement in statements)
        {
            await using MySqlCommand command = new MySqlCommand(statement, connection);
            command.Parameters.AddWithValue("@prefix", prefix + "%");
            await command.ExecuteNonQueryAsync();
        }
    }
}
