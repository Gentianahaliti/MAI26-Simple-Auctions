using System.Globalization;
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
/// Rule D4 (sheet "Regler", row 39) - integration tests through the API:
///
///     The first bid must be at least the start price (otherwise 400).
///     Test cases from the sheet: start price - 0,01; exactly the start price; start price + 0,01
///
/// These tests check that the API uses the rule:
///     1. Save an ongoing auction with start price 10 000 directly in the test database.
///     2. Start the API inside the test, and log in as a buyer.
///     3. Place the first bid on the auction.
///     4. Check the answer from the API, and what was saved in the database.
///
/// Requires the same test database as the other integration tests
/// (E1_TEST_CONNECTION_STRING).
/// </summary>
[Trait("Category", "Integration")]
[Trait("Rule", "D4")]
[Collection(DatabaseTestCollection.Name)]
public class BidFirstBidIntegrationTests
{
    private const string TestPassword = "FirstBid-Test-Password-123!";
    private const decimal StartPrice = 10000m;

    [Fact]
    public async Task FirstBidBelowStartPrice_ReturnsBadRequest_AndNothingIsSaved()
    {
        // Arrange: connect to the test database
        string connectionString = GetTestConnectionString();
        await using MySqlConnection connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        // Every test gets its own prefix, so that its test data can be found and deleted afterwards
        string prefix = $"d4-{Guid.NewGuid():N}";
        string sellerEmail = prefix + "-seller@example.test";
        string buyerEmail = prefix + "-buyer@example.test";

        try
        {
            // Arrange: a seller with an ongoing auction, and a buyer who is logged in
            int sellerId = await InsertUserAsync(connection, sellerEmail);
            await InsertUserAsync(connection, buyerEmail);
            int auctionId = await InsertOngoingAuctionAsync(connection, prefix, sellerId);
            await using WebApplication app = await StartApiAsync(connectionString);
            using HttpClient client = CreateClient(app);
            await LoginAsync(client, buyerEmail);

            // The first bid is 0,01 less than the start price
            var newBid = new { amount = 9999.99m };

            // Act: place the bid through the API
            using HttpResponseMessage response = await client.PostAsJsonAsync($"/api/auctions/{auctionId}/bids", newBid);

            // Assert: the API answers 400 Bad Request
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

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

    [Theory]
    [InlineData("10000")]     // exactly the start price (the boundary)
    [InlineData("10000.01")]  // start price + 0,01
    public async Task FirstBidAtLeastStartPrice_ReturnsCreated_AndBidIsSaved(string amountText)
    {
        // Arrange: connect to the test database
        string connectionString = GetTestConnectionString();
        await using MySqlConnection connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        string prefix = $"d4-{Guid.NewGuid():N}";
        string sellerEmail = prefix + "-seller@example.test";
        string buyerEmail = prefix + "-buyer@example.test";

        try
        {
            // Arrange: a seller with an ongoing auction, and a buyer who is logged in
            int sellerId = await InsertUserAsync(connection, sellerEmail);
            await InsertUserAsync(connection, buyerEmail);
            int auctionId = await InsertOngoingAuctionAsync(connection, prefix, sellerId);
            await using WebApplication app = await StartApiAsync(connectionString);
            using HttpClient client = CreateClient(app);
            await LoginAsync(client, buyerEmail);

            // The first bid is at least the start price
            decimal amount = decimal.Parse(amountText, CultureInfo.InvariantCulture);
            var newBid = new { amount = amount };

            // Act: place the bid through the API
            using HttpResponseMessage response = await client.PostAsJsonAsync($"/api/auctions/{auctionId}/bids", newBid);

            // Assert: the API answers 201 Created
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);

            // Assert: exactly one bid was saved, with the right amount
            int numberOfSavedBids = await CountBidsOnAuctionAsync(connection, auctionId);
            Assert.Equal(1, numberOfSavedBids);
            decimal savedAmount = await GetHighestBidAmountAsync(connection, auctionId);
            Assert.Equal(amount, savedAmount);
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

    // Reads the highest bid amount on the auction from the database
    private static async Task<decimal> GetHighestBidAmountAsync(MySqlConnection connection, int auctionId)
    {
        await using MySqlCommand command = new MySqlCommand(
            "SELECT MAX(amount) FROM bids WHERE auction_id = @auction;", connection);
        command.Parameters.AddWithValue("@auction", auctionId);
        object? result = await command.ExecuteScalarAsync();
        return Convert.ToDecimal(result);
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
