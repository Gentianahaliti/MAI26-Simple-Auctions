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

// Rad 19 (integrationstest): lika bud sparade i databasen -> det tidigaste budet vinner i API-svaret.
// Kräver samma testdatabas som övriga integrationstester (E1_TEST_CONNECTION_STRING, 127.0.0.1:3307).
public class BidTieBreakIntegrationTests
{
    private const string TestPassword = "Tie-Test-Password-123!";

    [Fact]
    public async Task EndedAuctionWithEqualHighestBids_EarliestBidderWins()
    {
        string connectionString = GetTestConnectionString();
        string prefix = $"tie-{Guid.NewGuid():N}";
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        try
        {
            int sellerId = await InsertUserAsync(connection, $"{prefix}-seller@example.test");
            int earlyBuyerId = await InsertUserAsync(connection, $"{prefix}-early@example.test");
            int lateBuyerId = await InsertUserAsync(connection, $"{prefix}-late@example.test");
            int auctionId = await InsertEndedAuctionAsync(connection, prefix, sellerId);

            // Det tidigaste budet läggs in först och får därför lägst id.
            await InsertBidAsync(connection, earlyBuyerId, auctionId, 75000m, DateTime.UtcNow.AddHours(-20));
            await InsertBidAsync(connection, lateBuyerId, auctionId, 75000m, DateTime.UtcNow.AddHours(-10));

            await using var app = await StartApiAsync(connectionString);
            using var client = CreateClient(app);
            using var response = await client.GetAsync($"/api/auctions/{auctionId}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.True(json.RootElement.GetProperty("ended").GetBoolean());
            Assert.Equal(75000m, json.RootElement.GetProperty("currentPrice").GetDecimal());
            Assert.Equal(earlyBuyerId, json.RootElement.GetProperty("winnerId").GetInt32());
        }
        finally
        {
            await DeleteTestDataAsync(connection, prefix);
        }
    }

   private static string GetTestConnectionString()
{
    string? connectionString = Environment.GetEnvironmentVariable("E1_TEST_CONNECTION_STRING");
    if (string.IsNullOrWhiteSpace(connectionString))
        throw new InvalidOperationException("Set E1_TEST_CONNECTION_STRING to the test database.");

    var settings = new MySqlConnectionStringBuilder(connectionString);

    bool isLocalTestDatabase =
        settings.Server == "127.0.0.1" &&
        settings.Port == 3307 &&
        settings.Database == "simple_auctions";

    bool remoteDatabaseOptedIn = string.Equals(
        Environment.GetEnvironmentVariable("E1_ALLOW_REMOTE_TEST_DATABASE"),
        "true",
        StringComparison.OrdinalIgnoreCase);

    bool isApprovedRemoteTestDatabase =
        settings.Server == "77.42.0.155" &&
        settings.Port == 3366 &&
        settings.Database == "user04";

    if (!isLocalTestDatabase && !(remoteDatabaseOptedIn && isApprovedRemoteTestDatabase))
        throw new InvalidOperationException(
            "Tests only run against the local test database or the explicitly approved remote test database.");

    return settings.ConnectionString;
}

    private static async Task<int> InsertUserAsync(MySqlConnection connection, string email)
    {
        string hash = new PasswordHasher<User>().HashPassword(new User(0, email, ""), TestPassword);
        await using var command = new MySqlCommand(
            "INSERT INTO users (email, first_name, last_name, password_hash) VALUES (@email, 'Test', 'User', @hash);",
            connection);
        command.Parameters.AddWithValue("@email", email);
        command.Parameters.AddWithValue("@hash", hash);
        await command.ExecuteNonQueryAsync();
        return checked((int)command.LastInsertedId);
    }

    private static async Task<int> InsertEndedAuctionAsync(MySqlConnection connection, string prefix, int sellerId)
    {
        await using var category = new MySqlCommand("SELECT id FROM vehicle_categories LIMIT 1;", connection);
        int categoryId = Convert.ToInt32(await category.ExecuteScalarAsync());

        await using var vehicle = new MySqlCommand("""
            INSERT INTO vehicles (brand, model, description, year, vehicle_category_id)
            VALUES (@brand, 'Test model', 'Test vehicle', 2020, @category);
            """, connection);
        vehicle.Parameters.AddWithValue("@brand", prefix);
        vehicle.Parameters.AddWithValue("@category", categoryId);
        await vehicle.ExecuteNonQueryAsync();
        int vehicleId = checked((int)vehicle.LastInsertedId);

        await using var auction = new MySqlCommand("""
            INSERT INTO auctions (name, vehicle_id, start_time, end_time, start_price, seller_id)
            VALUES (@name, @vehicle, @start, @end, 10000, @seller);
            """, connection);
        auction.Parameters.AddWithValue("@name", $"{prefix}-ended");
        auction.Parameters.AddWithValue("@vehicle", vehicleId);
        auction.Parameters.AddWithValue("@start", DateTime.UtcNow.AddHours(-48));
        auction.Parameters.AddWithValue("@end", DateTime.UtcNow.AddHours(-1));
        auction.Parameters.AddWithValue("@seller", sellerId);
        await auction.ExecuteNonQueryAsync();
        return checked((int)auction.LastInsertedId);
    }

    private static async Task InsertBidAsync(
        MySqlConnection connection, int buyerId, int auctionId, decimal amount, DateTime time)
    {
        await using var command = new MySqlCommand(
            "INSERT INTO bids (amount, time, buyer_id, auction_id) VALUES (@amount, @time, @buyer, @auction);",
            connection);
        command.Parameters.AddWithValue("@amount", amount);
        command.Parameters.AddWithValue("@time", time);
        command.Parameters.AddWithValue("@buyer", buyerId);
        command.Parameters.AddWithValue("@auction", auctionId);
        await command.ExecuteNonQueryAsync();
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
        builder.Services.AddSession();
        builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

        var app = builder.Build();
        app.UseSession();
        app.MapAuctionEndpoints();
        await app.StartAsync();
        return app;
    }

    private static HttpClient CreateClient(WebApplication app)
    {
        string address = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()?.Addresses.Single()
            ?? throw new InvalidOperationException("The test API did not start.");
        return new HttpClient { BaseAddress = new Uri(address) };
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
