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

// F1 (integrationstest): bara admin får avbryta en auktion.
// Kräver samma testdatabas som övriga integrationstester (E1_TEST_CONNECTION_STRING, 127.0.0.1:3307).
public class AdminCancelAuctionIntegrationTests
{
    private const string TestPassword = "Cancel-Test-Password-123!";

    [Fact]
    public async Task Admin_CanCancelAuction_AndCancelledAtIsSet()
    {
        await RunAsync(async (client, connection, prefix, auctionId) =>
        {
            await LoginAsync(client, $"{prefix}-admin@example.test");

            using var response = await client.PostAsync($"/api/auctions/{auctionId}/cancel", null);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.True(await IsCancelledAsync(connection, auctionId));
        });
    }

    [Fact]
    public async Task RegularUser_CannotCancelAuction_Forbidden()
    {
        await RunAsync(async (client, connection, prefix, auctionId) =>
        {
            await LoginAsync(client, $"{prefix}-user@example.test");

            using var response = await client.PostAsync($"/api/auctions/{auctionId}/cancel", null);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.False(await IsCancelledAsync(connection, auctionId));
        });
    }

    [Fact]
    public async Task LoggedOutUser_CannotCancelAuction_Unauthorized()
    {
        await RunAsync(async (client, connection, prefix, auctionId) =>
        {
            using var response = await client.PostAsync($"/api/auctions/{auctionId}/cancel", null);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.False(await IsCancelledAsync(connection, auctionId));
        });
    }

    [Fact]
    public async Task Admin_CancellingUnknownAuction_ReturnsNotFound()
    {
        await RunAsync(async (client, connection, prefix, auctionId) =>
        {
            await LoginAsync(client, $"{prefix}-admin@example.test");

            using var response = await client.PostAsync("/api/auctions/2147483647/cancel", null);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        });
    }

    // F2: bara auktioner som inte redan är avslutade eller avbrutna kan avbrytas.
    [Fact]
    public async Task Admin_CanCancelUpcomingAuction()
    {
        await RunAsync(async (client, connection, prefix, _) =>
        {
            int upcomingId = await InsertActiveAuctionAsync(connection, prefix, await GetSellerIdAsync(connection, prefix),
                startHours: 2, endHours: 48);
            await LoginAsync(client, $"{prefix}-admin@example.test");

            using var response = await client.PostAsync($"/api/auctions/{upcomingId}/cancel", null);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.True(await IsCancelledAsync(connection, upcomingId));
        });
    }

    [Fact]
    public async Task Admin_CannotCancelEndedAuction_Conflict()
    {
        await RunAsync(async (client, connection, prefix, _) =>
        {
            int endedId = await InsertActiveAuctionAsync(connection, prefix, await GetSellerIdAsync(connection, prefix),
                startHours: -48, endHours: -1);
            await LoginAsync(client, $"{prefix}-admin@example.test");

            using var response = await client.PostAsync($"/api/auctions/{endedId}/cancel", null);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.False(await IsCancelledAsync(connection, endedId));
        });
    }

    [Fact]
    public async Task Admin_CannotCancelAlreadyCancelledAuction_Conflict()
    {
        await RunAsync(async (client, connection, prefix, _) =>
        {
            int cancelledId = await InsertActiveAuctionAsync(connection, prefix, await GetSellerIdAsync(connection, prefix),
                cancelled: true);
            await LoginAsync(client, $"{prefix}-admin@example.test");

            using var response = await client.PostAsync($"/api/auctions/{cancelledId}/cancel", null);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        });
    }

    private static async Task<int> GetSellerIdAsync(MySqlConnection connection, string prefix)
    {
        await using var command = new MySqlCommand("SELECT id FROM users WHERE email = @email;", connection);
        command.Parameters.AddWithValue("@email", $"{prefix}-seller@example.test");
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    private static async Task RunAsync(Func<HttpClient, MySqlConnection, string, int, Task> test)
    {
        string connectionString = GetTestConnectionString();
        string prefix = $"f1-{Guid.NewGuid():N}";
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        try
        {
            await InsertUserAsync(connection, $"{prefix}-admin@example.test", isAdmin: true);
            await InsertUserAsync(connection, $"{prefix}-user@example.test", isAdmin: false);
            int sellerId = await InsertUserAsync(connection, $"{prefix}-seller@example.test", isAdmin: false);
            int auctionId = await InsertActiveAuctionAsync(connection, prefix, sellerId);

            await using var app = await StartApiAsync(connectionString);
            using var client = CreateClient(app);
            await test(client, connection, prefix, auctionId);
        }
        finally
        {
            await DeleteTestDataAsync(connection, prefix);
        }
    }

    private static async Task<bool> IsCancelledAsync(MySqlConnection connection, int auctionId)
    {
        await using var command = new MySqlCommand(
            "SELECT cancelled_at IS NOT NULL FROM auctions WHERE id = @id;", connection);
        command.Parameters.AddWithValue("@id", auctionId);
        return Convert.ToInt32(await command.ExecuteScalarAsync()) == 1;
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

    private static async Task<int> InsertUserAsync(MySqlConnection connection, string email, bool isAdmin)
    {
        string hash = new PasswordHasher<User>().HashPassword(new User(0, email, ""), TestPassword);
        await using var command = new MySqlCommand(
            "INSERT INTO users (email, password_hash, is_admin) VALUES (@email, @hash, @admin);", connection);
        command.Parameters.AddWithValue("@email", email);
        command.Parameters.AddWithValue("@hash", hash);
        command.Parameters.AddWithValue("@admin", isAdmin);
        await command.ExecuteNonQueryAsync();
        return checked((int)command.LastInsertedId);
    }

    private static async Task<int> InsertActiveAuctionAsync(
        MySqlConnection connection, string prefix, int sellerId,
        double startHours = -1, double endHours = 5, bool cancelled = false)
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
            INSERT INTO auctions (name, vehicle_id, start_time, end_time, start_price, seller_id, cancelled_at)
            VALUES (@name, @vehicle, @start, @end, 10000, @seller, @cancelled);
            """, connection);
        auction.Parameters.AddWithValue("@name", $"{prefix}-{Guid.NewGuid():N}");
        auction.Parameters.AddWithValue("@vehicle", vehicleId);
        auction.Parameters.AddWithValue("@start", DateTime.UtcNow.AddHours(startHours));
        auction.Parameters.AddWithValue("@end", DateTime.UtcNow.AddHours(endHours));
        auction.Parameters.AddWithValue("@cancelled", cancelled ? DateTime.UtcNow.AddMinutes(-30) : DBNull.Value);
        auction.Parameters.AddWithValue("@seller", sellerId);
        await auction.ExecuteNonQueryAsync();
        return checked((int)auction.LastInsertedId);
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
        app.MapAuctionEndpoints();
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
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = TestPassword });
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
