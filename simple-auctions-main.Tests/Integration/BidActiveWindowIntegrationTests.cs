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

[Trait("Category", "Integration")]
[Trait("Rule", "D2")]
[Collection(DatabaseTestCollection.Name)]
public sealed class BidActiveWindowIntegrationTests
{
    private const string TestPassword = "D2-Test-Password-123!";
    private const decimal BidAmount = 100m;

    [Theory]
    [InlineData("before", HttpStatusCode.BadRequest)]
    [InlineData("active", HttpStatusCode.Created)]
    [InlineData("ended", HttpStatusCode.BadRequest)]
    [InlineData("cancelled", HttpStatusCode.BadRequest)]
    public async Task BidWindowStateReturnsExpectedApiResponseAndPersistsOnlyAcceptedBids(
        string state,
        HttpStatusCode expectedStatus)
    {
        string connectionString = GetTestConnectionString();
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        string prefix = $"d2-window-{Guid.NewGuid():N}";
        try
        {
            int sellerId = await InsertUserAsync(connection, $"{prefix}-seller@example.test");
            int buyerId = await InsertUserAsync(connection, $"{prefix}-buyer@example.test");
            (DateTime startTime, DateTime endTime, DateTime? cancelledAt) = GetAuctionWindow(state);
            int auctionId = await InsertAuctionAsync(connection, prefix, sellerId, startTime, endTime, cancelledAt);

            await using var app = await StartApiAsync(connectionString);
            using var client = CreateClient(app);
            await LoginAsync(client, $"{prefix}-buyer@example.test");

            using HttpResponseMessage response = await client.PostAsJsonAsync(
                $"/api/auctions/{auctionId}/bids",
                new { amount = BidAmount });

            Assert.Equal(expectedStatus, response.StatusCode);

            int savedBids = await CountBidsOnAuctionAsync(connection, auctionId);
            if (state == "active")
            {
                Assert.Equal(1, savedBids);
                var bid = await response.Content.ReadFromJsonAsync<Bid>();
                Assert.NotNull(bid);
                Assert.Equal(BidAmount, bid.Amount);
                Assert.Equal(buyerId, bid.BuyerId);
                Assert.Equal(auctionId, bid.AuctionId);
            }
            else
            {
                Assert.Equal(0, savedBids);
                string body = await response.Content.ReadAsStringAsync();
                Assert.Contains(GetExpectedError(state), body);
            }
        }
        finally
        {
            await DeleteTestDataAsync(connection, prefix);
        }
    }

    private static (DateTime StartTime, DateTime EndTime, DateTime? CancelledAt) GetAuctionWindow(string state)
    {
        DateTime now = DateTime.UtcNow;
        return state switch
        {
            "before" => (now.AddMinutes(2), now.AddMinutes(10), null),
            "active" => (now.AddMinutes(-2), now.AddMinutes(10), null),
            "ended" => (now.AddMinutes(-10), now.AddMinutes(-2), null),
            "cancelled" => (now.AddMinutes(-2), now.AddMinutes(10), now.AddMinutes(-1)),
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown D2 test state.")
        };
    }

    private static string GetExpectedError(string state) => state switch
    {
        "before" => "Cannot place a bid before the auction has started.",
        "ended" => "Cannot place a bid on an auction that has already ended.",
        "cancelled" => "Cannot place a bid on a cancelled auction.",
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "The active state has no error.")
    };

    private static string GetTestConnectionString() =>
        TestDatabaseConnection.GetConnectionString(
            Environment.GetEnvironmentVariable("E1_TEST_CONNECTION_STRING"),
            Environment.GetEnvironmentVariable("E1_ALLOW_REMOTE_TEST_DATABASE"));

    private static async Task<int> InsertUserAsync(MySqlConnection connection, string email)
    {
        string hash = new PasswordHasher<User>().HashPassword(new User(0, email, ""), TestPassword);
        await using var command = new MySqlCommand(
            "INSERT INTO users (email, password_hash) VALUES (@email, @hash);", connection);
        command.Parameters.AddWithValue("@email", email);
        command.Parameters.AddWithValue("@hash", hash);
        await command.ExecuteNonQueryAsync();
        return checked((int)command.LastInsertedId);
    }

    private static async Task<int> InsertAuctionAsync(
        MySqlConnection connection,
        string prefix,
        int sellerId,
        DateTime startTime,
        DateTime endTime,
        DateTime? cancelledAt)
    {
        await using var categoryCommand = new MySqlCommand(
            "SELECT id FROM vehicle_categories LIMIT 1;", connection);
        int categoryId = Convert.ToInt32(await categoryCommand.ExecuteScalarAsync());

        await using var vehicleCommand = new MySqlCommand("""
            INSERT INTO vehicles (brand, model, description, year, vehicle_category_id)
            VALUES (@brand, 'D2 test model', 'D2 active-window integration test', 2020, @category);
            """, connection);
        vehicleCommand.Parameters.AddWithValue("@brand", prefix);
        vehicleCommand.Parameters.AddWithValue("@category", categoryId);
        await vehicleCommand.ExecuteNonQueryAsync();
        int vehicleId = checked((int)vehicleCommand.LastInsertedId);

        await using var auctionCommand = new MySqlCommand("""
            INSERT INTO auctions (name, vehicle_id, start_time, end_time, start_price, seller_id, cancelled_at)
            VALUES (@name, @vehicle, @start, @end, @startPrice, @seller, @cancelled);
            """, connection);
        auctionCommand.Parameters.AddWithValue("@name", $"{prefix}-auction");
        auctionCommand.Parameters.AddWithValue("@vehicle", vehicleId);
        auctionCommand.Parameters.AddWithValue("@start", startTime);
        auctionCommand.Parameters.AddWithValue("@end", endTime);
        auctionCommand.Parameters.AddWithValue("@startPrice", BidAmount);
        auctionCommand.Parameters.AddWithValue("@seller", sellerId);
        auctionCommand.Parameters.AddWithValue("@cancelled", (object?)cancelledAt ?? DBNull.Value);
        await auctionCommand.ExecuteNonQueryAsync();
        return checked((int)auctionCommand.LastInsertedId);
    }

    private static async Task<int> CountBidsOnAuctionAsync(MySqlConnection connection, int auctionId)
    {
        await using var command = new MySqlCommand(
            "SELECT COUNT(*) FROM bids WHERE auction_id = @auction;", connection);
        command.Parameters.AddWithValue("@auction", auctionId);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    private static async Task<WebApplication> StartApiAsync(string connectionString)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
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

        var app = builder.Build();
        app.UseSession();
        app.MapAuthEndpoints();
        app.MapBidEndpoints();
        await app.StartAsync();
        return app;
    }

    private static HttpClient CreateClient(WebApplication app)
    {
        string address = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()?.Addresses.Single()
            ?? throw new InvalidOperationException("The test API did not start.");
        return new HttpClient(new HttpClientHandler { CookieContainer = new CookieContainer() })
        {
            BaseAddress = new Uri(address)
        };
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        using HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email, password = TestPassword });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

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
            await using var command = new MySqlCommand(statement, connection);
            command.Parameters.AddWithValue("@prefix", $"{prefix}%");
            await command.ExecuteNonQueryAsync();
        }
    }
}
