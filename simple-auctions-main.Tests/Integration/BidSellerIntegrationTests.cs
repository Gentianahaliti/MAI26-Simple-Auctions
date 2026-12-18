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
/// Rule D3 (sheet "Regler") - integration tests through the API:
///
///     The seller is not allowed to bid on their own auction (otherwise 403 Forbidden).
///     Test cases from the sheet: the seller bids -> rejected; another user -> 201
///
/// These tests check that the API uses the rule:
///     1. Save an ongoing auction with start price 10 000 directly in the test database.
///     2. Start the API inside the test, and log in as the seller or as another user.
///     3. Place a bid of 10 000 on the auction. The amount itself is valid (rule D4),
///        so only the user decides if the bid is accepted.
///     4. Check the answer from the API, and what was saved in the database.
///
/// Requires the same test database as the other integration tests
/// (E1_TEST_CONNECTION_STRING).
/// </summary>
[Trait("Category", "Integration")]
[Trait("Rule", "D3")]
public class BidSellerIntegrationTests
{
    private const string TestPassword = "SellerBid-Test-Password-123!";
    private const decimal StartPrice = 10000m;

    [Fact]
    public async Task SellerBidsOnOwnAuction_ReturnsForbidden_AndNothingIsSaved()
    {
        // Arrange: connect to the test database
        string connectionString = GetTestConnectionString();
        await using MySqlConnection connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        // Every test gets its own prefix, so that its test data can be found and deleted afterwards
        string prefix = $"d3-{Guid.NewGuid():N}";
        string sellerEmail = prefix + "-seller@example.test";

        try
        {
            // Arrange: a seller with an ongoing auction. The SELLER is the one who logs in.
            int sellerId = await InsertUserAsync(connection, sellerEmail);
            int auctionId = await InsertOngoingAuctionAsync(connection, prefix, sellerId);
            await using WebApplication app = await StartApiAsync(connectionString);
            using HttpClient client = CreateClient(app);
            await LoginAsync(client, sellerEmail);

            // A bid that is exactly the start price, so the amount is valid
            var newBid = new { amount = StartPrice };

            // Act: the seller places a bid on their own auction
            using HttpResponseMessage response = await client.PostAsJsonAsync($"/api/auctions/{auctionId}/bids", newBid);

            // Assert: the API answers 403 Forbidden
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

            // Assert: no bid was saved on the auction
            int numberOfSavedBids = await CountBidsOnAuctionAsync(connection, auctionId);
            Assert.Equal(0, numberOfSavedBids);
        }
        finally
        {
            // Clean up: delete the test data, even if the test failed
            await DeleteTestDataAsync(connection, prefix);
        }
    }

    [Fact]
    public async Task AnotherUserBidsOnAuction_ReturnsCreated_AndBidIsSaved()
    {
        // Arrange: connect to the test database
        string connectionString = GetTestConnectionString();
        await using MySqlConnection connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        string prefix = $"d3-{Guid.NewGuid():N}";
        string sellerEmail = prefix + "-seller@example.test";
        string buyerEmail = prefix + "-buyer@example.test";

        try
        {
            // Arrange: a seller with an ongoing auction. ANOTHER user (the buyer) logs in.
            int sellerId = await InsertUserAsync(connection, sellerEmail);
            await InsertUserAsync(connection, buyerEmail);
            int auctionId = await InsertOngoingAuctionAsync(connection, prefix, sellerId);
            await using WebApplication app = await StartApiAsync(connectionString);
            using HttpClient client = CreateClient(app);
            await LoginAsync(client, buyerEmail);

            // A bid that is exactly the start price, so the amount is valid
            var newBid = new { amount = StartPrice };

            // Act: the buyer places a bid
            using HttpResponseMessage response = await client.PostAsJsonAsync($"/api/auctions/{auctionId}/bids", newBid);

            // Assert: the API answers 201 Created
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);

            // Assert: exactly one bid was saved on the auction
            int numberOfSavedBids = await CountBidsOnAuctionAsync(connection, auctionId);
            Assert.Equal(1, numberOfSavedBids);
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

    // Saves a vehicle and an ongoing auction (started 1 hour ago, ends in 1 day) with start price 10 000.
    // Returns the auction's id.
    private static async Task<int> InsertOngoingAuctionAsync(MySqlConnection connection, string prefix, int sellerId)
    {
        // Every vehicle needs a category, so take any category that exists
        await using MySqlCommand categoryCommand = new MySqlCommand(
            "SELECT id FROM vehicle_categories LIMIT 1;", connection);
        int categoryId = Convert.ToInt32(await categoryCommand.ExecuteScalarAsync());

        // Every auction needs its own vehicle. The brand gets the prefix, so that it can be deleted afterwards.
        await using MySqlCommand vehicleCommand = new MySqlCommand("""
            INSERT INTO vehicles (brand, model, description, year, vehicle_category_id)
            VALUES (@brand, 'Test model', 'Test vehicle', 2020, @category);
            """, connection);
        vehicleCommand.Parameters.AddWithValue("@brand", prefix);
        vehicleCommand.Parameters.AddWithValue("@category", categoryId);
        await vehicleCommand.ExecuteNonQueryAsync();
        int vehicleId = checked((int)vehicleCommand.LastInsertedId);

        await using MySqlCommand auctionCommand = new MySqlCommand("""
            INSERT INTO auctions (name, vehicle_id, start_time, end_time, start_price, seller_id)
            VALUES (@name, @vehicle, @start, @end, @startPrice, @seller);
            """, connection);
        auctionCommand.Parameters.AddWithValue("@name", prefix + "-ongoing");
        auctionCommand.Parameters.AddWithValue("@vehicle", vehicleId);
        auctionCommand.Parameters.AddWithValue("@start", DateTime.UtcNow.AddHours(-1));
        auctionCommand.Parameters.AddWithValue("@end", DateTime.UtcNow.AddDays(1));
        auctionCommand.Parameters.AddWithValue("@startPrice", StartPrice);
        auctionCommand.Parameters.AddWithValue("@seller", sellerId);
        await auctionCommand.ExecuteNonQueryAsync();
        return checked((int)auctionCommand.LastInsertedId);
    }

    // Counts how many bids the auction has in the database
    private static async Task<int> CountBidsOnAuctionAsync(MySqlConnection connection, int auctionId)
    {
        await using MySqlCommand command = new MySqlCommand(
            "SELECT COUNT(*) FROM bids WHERE auction_id = @auction;", connection);
        command.Parameters.AddWithValue("@auction", auctionId);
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
        app.MapBidEndpoints();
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
    // The order matters: bids point to auctions, and auctions point to vehicles and users.
    private static async Task DeleteTestDataAsync(MySqlConnection connection, string prefix)
    {
        string[] statements =
        [
            "DELETE bids FROM bids INNER JOIN auctions ON auctions.id = bids.auction_id WHERE auctions.name LIKE @prefix;",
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
