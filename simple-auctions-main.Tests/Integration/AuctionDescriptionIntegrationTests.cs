using System.Net;
using System.Net.Http.Json;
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
/// Rule B1 (sheet "Regler", row 26) - integration tests through the API:
///
///     Description is required, at most 2000 characters after trim (otherwise 400).
///
/// These tests check that the API uses the rule:
///     1. Start the API inside the test, and log in.
///     2. Try to create an auction with a missing, empty or too long description.
///     3. Check that the API answers 400, and that nothing was saved in the database.
///
/// Name, end time and start price are valid in every request, so that only the description is tested.
///
/// Requires the same test database as the other integration tests
/// (E1_TEST_CONNECTION_STRING).
/// </summary>
[Trait("Category", "Integration")]
[Trait("Rule", "B1")]
[Collection(DatabaseTestCollection.Name)]
public class AuctionDescriptionIntegrationTests
{
    private const string TestPassword = "Description-Test-Password-123!";

    [Fact]
    public async Task MissingDescription_ReturnsBadRequest_AndNothingIsSaved()
    {
        // Arrange: connect to the test database
        string connectionString = GetTestConnectionString();
        await using MySqlConnection connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        // Every test gets its own prefix, so that its test data can be found and deleted afterwards
        string prefix = $"b1-{Guid.NewGuid():N}";
        string email = prefix + "-seller@example.test";
        string auctionName = prefix + "-missing";

        try
        {
            // Arrange: create a user, start the API and log in
            await InsertUserAsync(connection, email);
            await using WebApplication app = await StartApiAsync(connectionString);
            using HttpClient client = CreateClient(app);
            await LoginAsync(client, email);

            // The request has no description
            var newAuction = new
            {
                name = auctionName,
                startTime = "2029-12-01T12:00:00Z",
                endTime = "2030-01-01T12:00:00Z",
                startPrice = 10000m,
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

    [Theory]
    [InlineData(' ', 0)]     // empty text ""
    [InlineData(' ', 3)]     // only spaces "   ", empty after Trim
    [InlineData('a', 2001)]  // max length + 1
    public async Task InvalidDescription_ReturnsBadRequest_AndNothingIsSaved(char letter, int length)
    {
        // Create the description: "letter" repeated "length" times
        string description = new string(letter, length);

        // Arrange: connect to the test database
        string connectionString = GetTestConnectionString();
        await using MySqlConnection connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        string prefix = $"b1-{Guid.NewGuid():N}";
        string email = prefix + "-seller@example.test";
        string auctionName = prefix + "-invalid";

        try
        {
            // Arrange: create a user, start the API and log in
            await InsertUserAsync(connection, email);
            await using WebApplication app = await StartApiAsync(connectionString);
            using HttpClient client = CreateClient(app);
            await LoginAsync(client, email);

            // The request has an invalid description
            var newAuction = new
            {
                name = auctionName,
                startTime = "2029-12-01T12:00:00Z",
                endTime = "2030-01-01T12:00:00Z",
                startPrice = 10000m,
                description = description,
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
