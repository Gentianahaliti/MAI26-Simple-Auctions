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
using SimpleAuctions;
using SimpleAuctions.Endpoints;
using SimpleAuctions.Models;
using SimpleAuctions.Repositories;

namespace simple_auctions_main.Tests.Integration;

/// <summary>
/// Rule B6 (sheet "Regler", row 31) - integration tests through the API:
///
///     Year is required and must be between 1900 and next year (otherwise 400).
///
/// These tests check that the API uses the rule:
///     1. Start the API inside the test, and log in.
///     2. Try to create an auction with a missing year, a year outside the range, or text instead of a number.
///     3. Check that the API answers 400, and that nothing was saved in the database.
///
/// Name, start time, end time, start price, description and model are valid in every request,
/// so that only the year is tested.
///
/// The API uses the real clock, so "max + 1" is calculated from today's year in the test.
///
/// Requires the same test database as the other integration tests
/// (E1_TEST_CONNECTION_STRING).
/// </summary>
[Trait("Category", "Integration")]
[Trait("Rule", "B6")]
[Collection(DatabaseTestCollection.Name)]
public class AuctionYearIntegrationTests
{
    private const string TestPassword = "Year-Test-Password-123!";

    [Fact]
    public async Task MissingYear_ReturnsBadRequest_AndNothingIsSaved()
    {
        // The request has no year
        string prefix = $"b6-{Guid.NewGuid():N}";
        string auctionName = prefix + "-missing";
        var newAuction = new { name = auctionName, startTime = "2029-12-01T12:00:00Z", endTime = "2030-01-01T12:00:00Z", startPrice = 10000m, description = "Test vehicle", model = "Test model" };

        await AssertAuctionIsRejectedAsync(prefix, auctionName, newAuction);
    }

    [Fact]
    public async Task YearBeforeMin_ReturnsBadRequest_AndNothingIsSaved()
    {
        // The request has the year 1899 (min - 1)
        string prefix = $"b6-{Guid.NewGuid():N}";
        string auctionName = prefix + "-before-min";
        var newAuction = new { name = auctionName, startTime = "2029-12-01T12:00:00Z", endTime = "2030-01-01T12:00:00Z", startPrice = 10000m, description = "Test vehicle", model = "Test model", year = 1899 };

        await AssertAuctionIsRejectedAsync(prefix, auctionName, newAuction);
    }

    [Fact]
    public async Task YearAfterMax_ReturnsBadRequest_AndNothingIsSaved()
    {
        // The max is next year, so max + 1 is this year + 2 (e.g. 2028 when it is 2026)
        int yearAfterMax = DateTimeOffset.UtcNow.Year + 2;
        string prefix = $"b6-{Guid.NewGuid():N}";
        string auctionName = prefix + "-after-max";
        var newAuction = new { name = auctionName, startTime = "2029-12-01T12:00:00Z", endTime = "2030-01-01T12:00:00Z", startPrice = 10000m, description = "Test vehicle", model = "Test model", year = yearAfterMax };

        await AssertAuctionIsRejectedAsync(prefix, auctionName, newAuction);
    }

    [Fact]
    public async Task YearAsText_ReturnsBadRequest_AndNothingIsSaved()
    {
        // The request has text instead of a number, e.g. { "year": "tjugotjugo" }
        string prefix = $"b6-{Guid.NewGuid():N}";
        string auctionName = prefix + "-text";
        var newAuction = new { name = auctionName, startTime = "2029-12-01T12:00:00Z", endTime = "2030-01-01T12:00:00Z", startPrice = 10000m, description = "Test vehicle", model = "Test model", year = "tjugotjugo" };

        await AssertAuctionIsRejectedAsync(prefix, auctionName, newAuction);
    }

    // The four tests above do the same thing with different requests, so the shared steps are here:
    // log in, send the request, and check that the API answers 400 and that nothing was saved.
    private static async Task AssertAuctionIsRejectedAsync(string prefix, string auctionName, object newAuction)
    {
        // Arrange: connect to the test database
        string connectionString = GetTestConnectionString();
        await using MySqlConnection connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        string email = prefix + "-seller@example.test";

        try
        {
            // Arrange: create a user, start the API and log in
            await InsertUserAsync(connection, email);
            await using WebApplication app = await StartApiAsync(connectionString);
            using HttpClient client = CreateClient(app);
            await LoginAsync(client, email);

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
        // Same error handling as Program.cs, so that "text instead of a number" is tested like in the real API
        builder.Services.AddProblemDetails();

        WebApplication app = builder.Build();
        app.UseApiExceptionHandler();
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
