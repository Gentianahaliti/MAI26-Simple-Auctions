using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;
using SimpleAuctions.Endpoints;
using SimpleAuctions.Models;
using SimpleAuctions.Repositories;

namespace simple_auctions_main.Tests.Integration;

/// <summary>
/// Rule 13 (sheet "Regler", row 14) - integration tests:
///
///     The end time must be in the future (otherwise 400).
///     The sheet says: "integrationstest: auktion och sluttid sparas korrekt i databasen".
///
/// These tests use the real API code and a real test database:
///     1. Start the API inside the test.
///     2. Log in and create an auction with an HTTP request.
///     3. Read the database directly and check what was saved.
///
/// Requires the same test database as the other integration tests
/// (E1_TEST_CONNECTION_STRING; see TestDatabaseConnection for which databases are allowed).
/// </summary>
[Trait("Category", "Integration")]
[Trait("Rule", "13")]
[Collection(DatabaseTestCollection.Name)]
public class AuctionEndTimeIntegrationTests
{
    private const string TestPassword = "EndTime-Test-Password-123!";

    [Fact]
    public async Task EndTimeInFuture_AuctionIsSaved_WithEndTimeInUtc()
    {
        // Arrange: connect to the test database
        string connectionString = GetTestConnectionString();
        await using MySqlConnection connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        // Every test gets its own prefix, so that its test data can be found and deleted afterwards
        string prefix = $"r13-{Guid.NewGuid():N}";
        string email = prefix + "-seller@example.test";
        string auctionName = prefix + "-future";

        try
        {
            // Arrange: create a user, start the API and log in
            int sellerId = await InsertUserAsync(connection, email);
            await using WebApplication app = await StartApiAsync(connectionString);
            using HttpClient client = CreateClient(app);
            await LoginAsync(client, email);

            // The end time is sent with the offset +02:00.
            // 14:00 with offset +02:00 is the same point in time as 12:00 UTC.
            // The start price is valid (rule B2), so that only the end time is tested
            var newAuction = new
            {
                name = auctionName,
                startTime = "2029-12-01T14:00:00+02:00",
                endTime = "2030-01-01T14:00:00+02:00",
                startPrice = 10000m,
                description = "Test vehicle",
                model = "Test model",
                year = 2020,
                brand = prefix,
                category = "Bilar"
            };

            // Act: create the auction through the API
            using HttpResponseMessage response = await client.PostAsJsonAsync("/api/auctions", newAuction);

            // Assert: the API answers 201 Created
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);

            // Get the id of the new auction from the response
            string responseText = await response.Content.ReadAsStringAsync();
            using JsonDocument json = JsonDocument.Parse(responseText);
            int auctionId = json.RootElement.GetProperty("id").GetInt32();

            // Assert: the auction is saved in the database, with the end time in UTC
            await using MySqlCommand command = new MySqlCommand(
                "SELECT name, end_time, seller_id FROM auctions WHERE id = @id;", connection);
            command.Parameters.AddWithValue("@id", auctionId);
            await using MySqlDataReader reader = await command.ExecuteReaderAsync();

            bool auctionWasFound = await reader.ReadAsync();
            Assert.True(auctionWasFound);

            string savedName = reader.GetString("name");
            DateTime savedEndTime = reader.GetDateTime("end_time");
            int savedSellerId = reader.GetInt32("seller_id");

            DateTime expectedEndTimeUtc = new DateTime(2030, 1, 1, 12, 0, 0);
            Assert.Equal(auctionName, savedName);
            Assert.Equal(expectedEndTimeUtc, savedEndTime);
            Assert.Equal(sellerId, savedSellerId);
        }
        finally
        {
            // Clean up: delete the test data, even if the test failed
            await DeleteTestDataAsync(connection, prefix);
        }
    }

    [Fact]
    public async Task EndTimeOneMinuteAgo_ReturnsBadRequest_AndNothingIsSaved()
    {
        // Arrange: connect to the test database
        string connectionString = GetTestConnectionString();
        await using MySqlConnection connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        string prefix = $"r13-{Guid.NewGuid():N}";
        string email = prefix + "-seller@example.test";
        string auctionName = prefix + "-past";

        try
        {
            // Arrange: create a user, start the API and log in
            await InsertUserAsync(connection, email);
            await using WebApplication app = await StartApiAsync(connectionString);
            using HttpClient client = CreateClient(app);
            await LoginAsync(client, email);

            // The end time was one minute ago
            // The start time is valid (one hour ago, before the end time), so the end time is the only error.
            DateTimeOffset oneHourAgo = DateTimeOffset.UtcNow.AddHours(-1);
            DateTimeOffset oneMinuteAgo = DateTimeOffset.UtcNow.AddMinutes(-1);
            // The start price is valid (rule B2), so that only the end time is tested
            var newAuction = new
            {
                name = auctionName,
                startTime = oneHourAgo,
                endTime = oneMinuteAgo,
                startPrice = 10000m,
                description = "Test vehicle",
                model = "Test model",
                year = 2020
            };

            // Act: try to create the auction through the API
            using HttpResponseMessage response = await client.PostAsJsonAsync("/api/auctions", newAuction);

            // Assert: the API answers 400 Bad Request
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            // Assert: no auction with this name was saved in the database
            int numberOfSavedAuctions = await CountAuctionsWithNameAsync(connection, auctionName);
            Assert.Equal(0, numberOfSavedAuctions);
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

    // Counts how many auctions in the database have exactly this name
    private static async Task<int> CountAuctionsWithNameAsync(MySqlConnection connection, string name)
    {
        await using MySqlCommand command = new MySqlCommand(
            "SELECT COUNT(*) FROM auctions WHERE name = @name;", connection);
        command.Parameters.AddWithValue("@name", name);
        object? result = await command.ExecuteScalarAsync();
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
            "DELETE FROM vehicles WHERE brand LIKE @prefix;",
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
