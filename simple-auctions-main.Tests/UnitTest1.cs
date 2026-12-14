using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;
using SimpleAuctions.Endpoints;
using SimpleAuctions.Models;
using SimpleAuctions.Repositories;

namespace simple_auctions_main.Tests;

public class AuctionEndpointsTests
{
    private const string TestPassword = "E3-Test-Password-123!";

   [Fact]
public async Task GetMyAuctionsRequiresAuthentication()
{
    string connectionString = GetTestConnectionString();

    await using var app = await StartApiAsync(connectionString);
    using var client = CreateClient(app);
    using var response = await client.GetAsync("/api/auctions/mine");

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
}

    [Fact]
    public async Task GetAllReturnsActiveAuctionsNewestFirst()
    {
        string connectionString = GetTestConnectionString();
        await VerifyTestDatabaseAsync(connectionString);

        string prefix = $"e1-{Guid.NewGuid():N}";
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        try
        {
            int sellerId = await InsertUserAsync(connection, $"{prefix}-seller@example.test");
            int categoryId = await GetCarCategoryIdAsync(connection);
            DateTime now = DateTime.UtcNow;

            await InsertAuctionAsync(connection, prefix, "active", sellerId, categoryId,
                now.AddHours(-2), now.AddDays(-1), now.AddDays(1));
            await InsertAuctionAsync(connection, prefix, "tie-first", sellerId, categoryId,
                now.AddHours(-1), now.AddDays(-1), now.AddDays(1));
            await InsertAuctionAsync(connection, prefix, "tie-second", sellerId, categoryId,
                now.AddHours(-1), now.AddDays(-1), now.AddDays(1));
            await InsertAuctionAsync(connection, prefix, "newest", sellerId, categoryId,
                now.AddMinutes(-30), now.AddDays(-1), now.AddDays(1));
            await InsertAuctionAsync(connection, prefix, "upcoming", sellerId, categoryId,
                now.AddMinutes(-1), now.AddDays(1), now.AddDays(2));
            await InsertAuctionAsync(connection, prefix, "ended", sellerId, categoryId,
                now.AddMinutes(-1), now.AddDays(-2), now.AddDays(-1));
            await InsertAuctionAsync(connection, prefix, "cancelled", sellerId, categoryId,
                now, now.AddDays(-1), now.AddDays(1), now);

            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:AuctionDatabase"] = connectionString
                })
                .Build();
            var repository = new AuctionRepository(configuration);

            List<string> auctionNames = (await repository.GetAll())
                .Where(auction => auction.Name.StartsWith(prefix, StringComparison.Ordinal))
                .Select(auction => auction.Name)
                .ToList();

            Assert.Equal(new[]
            {
                $"{prefix}-newest",
                $"{prefix}-tie-first",
                $"{prefix}-tie-second",
                $"{prefix}-active"
            }, auctionNames);
        }
        finally
        {
            await DeleteTestDataAsync(connection, prefix);
        }
    }

    [Fact]
    public async Task GetMyAuctionsReturnsUpcomingAndEndedAuctionsWithAndWithoutBids()
    {
        string connectionString = GetTestConnectionString();
        await VerifyTestDatabaseAsync(connectionString);

        string prefix = $"e3-{Guid.NewGuid():N}";
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        try
        {
            int sellerId = await InsertUserAsync(connection, $"{prefix}-seller@example.test");
            int otherSellerId = await InsertUserAsync(connection, $"{prefix}-other@example.test");
            int categoryId = await GetCarCategoryIdAsync(connection);
            DateTime now = DateTime.UtcNow;

            await InsertAuctionAsync(connection, prefix, "upcoming-no-bids", sellerId, categoryId,
                now, now.AddDays(1), now.AddDays(2));
            await InsertAuctionAsync(connection, prefix, "ended-no-bids", sellerId, categoryId,
                now, now.AddDays(-2), now.AddDays(-1));
            int endedWithBidsId = await InsertAuctionAsync(connection, prefix, "ended-with-bids",
                sellerId, categoryId, now, now.AddDays(-3), now.AddDays(-1));
            await InsertAuctionAsync(connection, prefix, "other-seller", otherSellerId, categoryId,
                now, now.AddDays(-1), now.AddDays(1));
            await InsertBidAsync(connection, otherSellerId, endedWithBidsId, 12000m);

            await using var app = await StartApiAsync(connectionString);
            using var client = CreateClient(app);
            await LoginAsync(client, $"{prefix}-seller@example.test");

            using var response = await client.GetAsync("/api/auctions/mine");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            List<Auction>? auctions = await response.Content.ReadFromJsonAsync<List<Auction>>();
            Assert.NotNull(auctions);
            Assert.Equal(new[]
            {
                $"{prefix}-ended-no-bids",
                $"{prefix}-ended-with-bids",
                $"{prefix}-upcoming-no-bids"
            }, auctions.Select(auction => auction.Name).OrderBy(name => name, StringComparer.Ordinal));
            Assert.All(auctions, auction => Assert.Equal(sellerId, auction.SellerId));
        }
        finally
        {
            await DeleteTestDataAsync(connection, prefix);
        }
    }

    [Fact]
    public async Task GetAllSupportsOtherSortOptionsAndRejectsUnknownSort()
    {
        string connectionString = GetTestConnectionString();
        await VerifyTestDatabaseAsync(connectionString);

        string prefix = $"e1-{Guid.NewGuid():N}";
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        try
        {
            int sellerId = await InsertUserAsync(connection, $"{prefix}-seller@example.test");
            int buyerId = await InsertUserAsync(connection, $"{prefix}-buyer@example.test");
            int categoryId = await GetCarCategoryIdAsync(connection);
            DateTime now = DateTime.UtcNow;
            DateTime startTime = now.AddDays(-1);

            int endingAfterTieId = await InsertAuctionAsync(connection, prefix, "ending-after-tie",
                sellerId, categoryId, now.AddHours(-4), startTime, now.AddHours(1), startPrice: 10000m);
            await InsertAuctionAsync(connection, prefix, "ending-first",
                sellerId, categoryId, now.AddHours(-3), startTime, now.AddMinutes(30), startPrice: 20000m);
            int endingTieId = await InsertAuctionAsync(connection, prefix, "ending-tie",
                sellerId, categoryId, now.AddHours(-2), startTime, now.AddMinutes(30), startPrice: 10000m);
            int mostBidsId = await InsertAuctionAsync(connection, prefix, "most-bids",
                sellerId, categoryId, now.AddHours(-1), startTime, now.AddHours(3), startPrice: 15000m);

            await InsertBidAsync(connection, buyerId, endingAfterTieId, 12000m);
            await InsertBidAsync(connection, buyerId, endingAfterTieId, 15000m);
            await InsertBidAsync(connection, buyerId, endingTieId, 15000m);
            await InsertBidAsync(connection, buyerId, mostBidsId, 18000m);
            await InsertBidAsync(connection, buyerId, mostBidsId, 20000m);

            await using var app = await StartApiAsync(connectionString);
            using var client = CreateClient(app);

            Assert.Equal(new[]
            {
                $"{prefix}-most-bids",
                $"{prefix}-ending-tie",
                $"{prefix}-ending-first",
                $"{prefix}-ending-after-tie"
            }, await GetAuctionNamesAsync(client, "/api/auctions", prefix));
            Assert.Equal(new[]
            {
                $"{prefix}-ending-first",
                $"{prefix}-ending-tie",
                $"{prefix}-ending-after-tie",
                $"{prefix}-most-bids"
            }, await GetAuctionNamesAsync(client, "/api/auctions?sort=endingSoon", prefix));
            Assert.Equal(new[]
            {
                $"{prefix}-ending-after-tie",
                $"{prefix}-ending-tie",
                $"{prefix}-ending-first",
                $"{prefix}-most-bids"
            }, await GetAuctionNamesAsync(client, "/api/auctions?sort=priceLow", prefix));
            Assert.Equal(new[]
            {
                $"{prefix}-ending-first",
                $"{prefix}-most-bids",
                $"{prefix}-ending-after-tie",
                $"{prefix}-ending-tie"
            }, await GetAuctionNamesAsync(client, "/api/auctions?sort=priceHigh", prefix));
            Assert.Equal(new[]
            {
                $"{prefix}-ending-after-tie",
                $"{prefix}-most-bids",
                $"{prefix}-ending-tie",
                $"{prefix}-ending-first"
            }, await GetAuctionNamesAsync(client, "/api/auctions?sort=mostBids", prefix));

            using var response = await client.GetAsync("/api/auctions?sort=unknown");
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
        finally
        {
            await DeleteTestDataAsync(connection, prefix);
        }
    }

    [Fact]
    public async Task GetAllFiltersByStatusAndDefaultsToActive()
    {
        string connectionString = GetTestConnectionString();
        await VerifyTestDatabaseAsync(connectionString);

        string prefix = $"e2-{Guid.NewGuid():N}";
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        try
        {
            int sellerId = await InsertUserAsync(connection, $"{prefix}-seller@example.test");
            int categoryId = await GetCarCategoryIdAsync(connection);
            DateTime now = DateTime.UtcNow;

            await InsertAuctionAsync(connection, prefix, "active", sellerId, categoryId,
                now, now.AddDays(-1), now.AddDays(1));
            await InsertAuctionAsync(connection, prefix, "upcoming", sellerId, categoryId,
                now, now.AddDays(1), now.AddDays(2));
            await InsertAuctionAsync(connection, prefix, "ended", sellerId, categoryId,
                now, now.AddDays(-2), now.AddDays(-1));
            await InsertAuctionAsync(connection, prefix, "cancelled", sellerId, categoryId,
                now, now.AddDays(-1), now.AddDays(1), now);

            await using var app = await StartApiAsync(connectionString);
            using var client = CreateClient(app);

            Assert.Equal(new[] { $"{prefix}-active" },
                await GetAuctionNamesAsync(client, "/api/auctions", prefix));
            Assert.Equal(new[] { $"{prefix}-active" },
                await GetAuctionNamesAsync(client, "/api/auctions?status=active", prefix));
            Assert.Equal(new[] { $"{prefix}-upcoming" },
                await GetAuctionNamesAsync(client, "/api/auctions?status=upcoming", prefix));
            Assert.Equal(new[] { $"{prefix}-ended" },
                await GetAuctionNamesAsync(client, "/api/auctions?status=ended", prefix));
            Assert.Equal(new[] { $"{prefix}-cancelled" },
                await GetAuctionNamesAsync(client, "/api/auctions?status=cancelled", prefix));
        }
        finally
        {
            await DeleteTestDataAsync(connection, prefix);
        }
    }

    [Fact]
    public async Task GetAllRejectsUnknownStatus()
    {
        string connectionString = GetTestConnectionString();
        await VerifyTestDatabaseAsync(connectionString);

        await using var app = await StartApiAsync(connectionString);
        using var client = CreateClient(app);

        using var response = await client.GetAsync("/api/auctions?status=unknown");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetMyBidAuctionsRequiresAuthentication()
    {
        string connectionString = GetTestConnectionString();

        await using var app = await StartApiAsync(connectionString);
        using var client = CreateClient(app);
        using var response = await client.GetAsync("/api/auctions/my-bids");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetMyBidAuctionsReturnsUniqueAuctionsForSignedInBidder()
    {
        string connectionString = GetTestConnectionString();
        await VerifyTestDatabaseAsync(connectionString);

        string prefix = $"e4-{Guid.NewGuid():N}";
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        try
        {
            int sellerId = await InsertUserAsync(connection, $"{prefix}-seller@example.test");
            int bidderId = await InsertUserAsync(connection, $"{prefix}-bidder@example.test");
            int otherBidderId = await InsertUserAsync(connection, $"{prefix}-other-bidder@example.test");
            int categoryId = await GetCarCategoryIdAsync(connection);
            DateTime now = DateTime.UtcNow;

            int endedAuctionId = await InsertAuctionAsync(connection, prefix, "ended-with-multiple-bids",
                sellerId, categoryId, now.AddDays(-4), now.AddDays(-3), now.AddDays(-1));
            int activeAuctionId = await InsertAuctionAsync(connection, prefix, "active-with-bid",
                sellerId, categoryId, now.AddDays(-1), now.AddHours(-1), now.AddDays(1));
            int otherOnlyAuctionId = await InsertAuctionAsync(connection, prefix, "ended-with-other-bid",
                sellerId, categoryId, now.AddDays(-4), now.AddDays(-3), now.AddDays(-1));

            await InsertBidAsync(connection, bidderId, endedAuctionId, 12000m);
            await InsertBidAsync(connection, bidderId, endedAuctionId, 13000m);
            await InsertBidAsync(connection, bidderId, activeAuctionId, 11000m);
            await InsertBidAsync(connection, otherBidderId, otherOnlyAuctionId, 12500m);

            await using var app = await StartApiAsync(connectionString);
            using var client = CreateClient(app);
            await LoginAsync(client, $"{prefix}-bidder@example.test");

            using var response = await client.GetAsync(
                $"/api/auctions/my-bids?userId={otherBidderId}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            List<Auction>? auctions = await response.Content.ReadFromJsonAsync<List<Auction>>();
            Assert.NotNull(auctions);
            Assert.Equal(2, auctions.Count);
            Assert.Equal(new[]
            {
                $"{prefix}-active-with-bid",
                $"{prefix}-ended-with-multiple-bids"
            }, auctions.Select(auction => auction.Name).OrderBy(name => name, StringComparer.Ordinal));
            Assert.Equal(2, auctions.Select(auction => auction.Id).Distinct().Count());
        }
        finally
        {
            await DeleteTestDataAsync(connection, prefix);
        }
    }

    [Fact]
    public async Task RegisterStoresHashedPasswordAndOmitsItFromResponse()
    {
        string connectionString = GetTestConnectionString();
        await VerifyTestDatabaseAsync(connectionString);

        string prefix = $"rule4-{Guid.NewGuid():N}";
        string email = $"{prefix}@example.test";
        const string password = "Rule4-Test-Password-123!";
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        try
        {
            await using var app = await StartApiAsync(connectionString);
            using var client = CreateClient(app);
        using var response = await client.PostAsJsonAsync("/api/users", new
{
    firstName = "Test",
    lastName = "User",
    email,
    password
});
string responseBody = await response.Content.ReadAsStringAsync();
Console.WriteLine($"Registration response: {responseBody}");

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var userResponse = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
            Assert.Equal(email, userResponse.GetProperty("email").GetString());
            Assert.False(userResponse.TryGetProperty("password", out _));
            Assert.False(userResponse.TryGetProperty("passwordHash", out _));
            Assert.False(userResponse.TryGetProperty("password_hash", out _));

            int userId = userResponse.GetProperty("id").GetInt32();
            await using var command = new MySqlCommand(
                "SELECT password_hash FROM users WHERE id = @id;", connection);
            command.Parameters.AddWithValue("@id", userId);
            string passwordHash = (string?)await command.ExecuteScalarAsync()
                ?? throw new InvalidOperationException("The registered user's password hash was not stored.");
            Assert.NotEqual(password, passwordHash);
            Assert.Equal(PasswordVerificationResult.Success,
                new PasswordHasher<User>().VerifyHashedPassword(
                    new User(userId, email, passwordHash), passwordHash, password));
        }
        finally
        {
            await DeleteTestDataAsync(connection, prefix);
        }
    }

    [Fact]
    public async Task LoginSetsSessionCookieAndReturnsCurrentUser()
    {
        string connectionString = GetTestConnectionString();
        await VerifyTestDatabaseAsync(connectionString);

        string prefix = $"rule78-{Guid.NewGuid():N}";
        string email = $"{prefix}-user@example.test";
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        try
        {
            int userId = await InsertUserAsync(connection, email);
            await using var app = await StartApiAsync(connectionString);
            using var client = CreateClient(app);

            var sessionOptions = app.Services
                .GetRequiredService<Microsoft.Extensions.Options.IOptions<Microsoft.AspNetCore.Builder.SessionOptions>>()
                .Value;
            Assert.Equal(TimeSpan.FromMinutes(30), sessionOptions.IdleTimeout);

            using var anonymousResponse = await client.GetAsync("/api/auth/login");
            Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

            using var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new
            {
                email,
                password = TestPassword
            });
            Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
            string sessionCookie = Assert.Single(loginResponse.Headers.GetValues("Set-Cookie")
                .Where(cookie => cookie.StartsWith("SimpleAuctions.Session=", StringComparison.Ordinal)));
            Assert.Contains("httponly", sessionCookie.ToLowerInvariant());
            Assert.Contains("samesite=strict", sessionCookie.ToLowerInvariant());

            using var currentUserResponse = await client.GetAsync("/api/auth/login");
            Assert.Equal(HttpStatusCode.OK, currentUserResponse.StatusCode);
            var currentUser = await currentUserResponse.Content
                .ReadFromJsonAsync<System.Text.Json.JsonElement>();
            Assert.True(currentUser.GetProperty("authenticated").GetBoolean());
            Assert.Equal(userId, currentUser.GetProperty("user").GetProperty("id").GetInt32());
            Assert.Equal(email, currentUser.GetProperty("user").GetProperty("email").GetString());
            Assert.False(currentUser.GetProperty("user").TryGetProperty("passwordHash", out _));
        }
        finally
        {
            await DeleteTestDataAsync(connection, prefix);
        }
    }

    [Fact]
    public async Task CreateBidRequiresAuthenticationAndValidatesAuctionAndPrecision()
    {
        string connectionString = GetTestConnectionString();
        await VerifyTestDatabaseAsync(connectionString);

        string prefix = $"rule20-{Guid.NewGuid():N}";
        string email = $"{prefix}-user@example.test";
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        try
        {
            int userId = await InsertUserAsync(connection, email);
            int categoryId = await GetCarCategoryIdAsync(connection);
            DateTime now = DateTime.UtcNow;
            int auctionId = await InsertAuctionAsync(connection, prefix, "active",
                userId, categoryId, now, now.AddDays(-1), now.AddDays(1));

            await using var app = await StartApiAsync(connectionString);
            using var anonymousClient = CreateClient(app);
            using var anonymousResponse = await anonymousClient.PostAsJsonAsync(
                $"/api/auctions/{auctionId}/bids", new { amount = 10.55m });
            Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

            using var authenticatedClient = CreateClient(app);
            await LoginAsync(authenticatedClient, email);

            using var missingAuctionResponse = await authenticatedClient.PostAsJsonAsync(
                $"/api/auctions/{int.MaxValue}/bids", new { amount = 10m });
            Assert.Equal(HttpStatusCode.NotFound, missingAuctionResponse.StatusCode);

            foreach (decimal amount in new[] { 10m, 10.5m, 10.55m })
            {
                using var validBidResponse = await authenticatedClient.PostAsJsonAsync(
                    $"/api/auctions/{auctionId}/bids", new { amount });
                Assert.Equal(HttpStatusCode.Created, validBidResponse.StatusCode);
            }

            using var invalidBidResponse = await authenticatedClient.PostAsJsonAsync(
                $"/api/auctions/{auctionId}/bids", new { amount = 10.555m });
            Assert.Equal(HttpStatusCode.BadRequest, invalidBidResponse.StatusCode);
        }
        finally
        {
            await DeleteTestDataAsync(connection, prefix);
        }
    }

    [Fact]
    public async Task GetAuctionDetailsShowsWhetherAuctionHasEnded()
    {
        string connectionString = GetTestConnectionString();
        await VerifyTestDatabaseAsync(connectionString);

        string prefix = $"rule16-{Guid.NewGuid():N}";
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        try
        {
            int sellerId = await InsertUserAsync(connection, $"{prefix}-seller@example.test");
            int firstBidderId = await InsertUserAsync(connection, $"{prefix}-first-bidder@example.test");
            int secondBidderId = await InsertUserAsync(connection, $"{prefix}-second-bidder@example.test");
            int thirdBidderId = await InsertUserAsync(connection, $"{prefix}-third-bidder@example.test");
            int categoryId = await GetCarCategoryIdAsync(connection);
            DateTime now = DateTime.UtcNow;

            int endedAuctionId = await InsertAuctionAsync(connection, prefix, "ended",
                sellerId, categoryId, now, now.AddDays(-2), now.AddDays(-1));
            int activeAuctionId = await InsertAuctionAsync(connection, prefix, "active",
                sellerId, categoryId, now, now.AddDays(-1), now.AddDays(1));
            int endedWithoutBidsId = await InsertAuctionAsync(connection, prefix, "ended-without-bids",
                sellerId, categoryId, now, now.AddDays(-2), now.AddDays(-1));
            await InsertBidAsync(connection, firstBidderId, endedAuctionId, 15000m);
            await InsertBidAsync(connection, secondBidderId, endedAuctionId, 15000m);
            await InsertBidAsync(connection, thirdBidderId, endedAuctionId, 12000m);
            await InsertBidAsync(connection, thirdBidderId, activeAuctionId, 11000m);

            await using var app = await StartApiAsync(connectionString);
            using var client = CreateClient(app);

            using var endedResponse = await client.GetAsync($"/api/auctions/{endedAuctionId}");
            Assert.Equal(HttpStatusCode.OK, endedResponse.StatusCode);
            var endedDetails = await endedResponse.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
            Assert.True(endedDetails.GetProperty("ended").GetBoolean());
            Assert.Equal(15000m, endedDetails.GetProperty("currentPrice").GetDecimal());
            Assert.Equal(firstBidderId, endedDetails.GetProperty("winnerId").GetInt32());

            using var activeResponse = await client.GetAsync($"/api/auctions/{activeAuctionId}");
            Assert.Equal(HttpStatusCode.OK, activeResponse.StatusCode);
            var activeDetails = await activeResponse.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
            Assert.False(activeDetails.GetProperty("ended").GetBoolean());
            Assert.Equal(11000m, activeDetails.GetProperty("currentPrice").GetDecimal());
            Assert.Equal(System.Text.Json.JsonValueKind.Null,
                activeDetails.GetProperty("winnerId").ValueKind);

            using var endedWithoutBidsResponse = await client.GetAsync($"/api/auctions/{endedWithoutBidsId}");
            Assert.Equal(HttpStatusCode.OK, endedWithoutBidsResponse.StatusCode);
            var endedWithoutBidsDetails = await endedWithoutBidsResponse.Content
                .ReadFromJsonAsync<System.Text.Json.JsonElement>();
            Assert.Equal(System.Text.Json.JsonValueKind.Null,
                endedWithoutBidsDetails.GetProperty("currentPrice").ValueKind);
            Assert.Equal(System.Text.Json.JsonValueKind.Null,
                endedWithoutBidsDetails.GetProperty("winnerId").ValueKind);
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
            throw new InvalidOperationException("Set E1_TEST_CONNECTION_STRING to the local E1 test database.");

        var settings = new MySqlConnectionStringBuilder(connectionString);
        if (settings.Server != "127.0.0.1" || settings.Port != 3307 || settings.Database != "simple_auctions")
            throw new InvalidOperationException("Tests only run against 127.0.0.1:3307/simple_auctions.");

        return settings.ConnectionString;
    }

    private static async Task VerifyTestDatabaseAsync(string connectionString)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand("SELECT DATABASE(), @@port;", connection);
        await using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync()
            || reader.GetString(0) != "simple_auctions"
            || Convert.ToInt32(reader.GetValue(1)) != 3306)
            throw new InvalidOperationException("The test connection did not reach the local test database.");
    }

    private static async Task<int> InsertUserAsync(MySqlConnection connection, string email)
    {
        var user = new User(0, email, "");
        string passwordHash = new PasswordHasher<User>().HashPassword(user, TestPassword);
        await using var command = new MySqlCommand("""
            INSERT INTO users (email, first_name, last_name, password_hash)
            VALUES (@email, 'Test', 'User', @password);
            """, connection);
        command.Parameters.AddWithValue("@email", email);
        command.Parameters.AddWithValue("@password", passwordHash);
        await command.ExecuteNonQueryAsync();
        return checked((int)command.LastInsertedId);
    }

    private static async Task<int> GetCarCategoryIdAsync(MySqlConnection connection)
    {
        await using var command = new MySqlCommand(
            "SELECT id FROM vehicle_categories WHERE name = 'bilar';", connection);
        object? result = await command.ExecuteScalarAsync();
        return result is null
            ? throw new InvalidOperationException("The bilar test category is missing.")
            : Convert.ToInt32(result);
    }

    private static async Task<int> InsertAuctionAsync(
        MySqlConnection connection,
        string prefix,
        string name,
        int sellerId,
        int categoryId,
        DateTime createdAt,
        DateTime startTime,
        DateTime endTime,
        DateTime? cancelledAt = null,
        decimal startPrice = 10000m)
    {
        string auctionName = $"{prefix}-{name}";
        await using var vehicleCommand = new MySqlCommand("""
            INSERT INTO vehicles (brand, model, description, year, vehicle_category_id)
            VALUES (@brand, 'Test model', 'Test vehicle', 2020, @category);
            """, connection);
        vehicleCommand.Parameters.AddWithValue("@brand", auctionName);
        vehicleCommand.Parameters.AddWithValue("@category", categoryId);
        await vehicleCommand.ExecuteNonQueryAsync();
        int vehicleId = checked((int)vehicleCommand.LastInsertedId);

        await using var auctionCommand = new MySqlCommand("""
            INSERT INTO auctions
                (name, vehicle_id, start_time, end_time, start_price, seller_id, cancelled_at, created_at)
            VALUES
                (@name, @vehicle, @start, @end, @price, @seller, @cancelled, @created);
            """, connection);
        auctionCommand.Parameters.AddWithValue("@name", auctionName);
        auctionCommand.Parameters.AddWithValue("@vehicle", vehicleId);
        auctionCommand.Parameters.AddWithValue("@start", startTime);
        auctionCommand.Parameters.AddWithValue("@end", endTime);
        auctionCommand.Parameters.AddWithValue("@seller", sellerId);
        auctionCommand.Parameters.AddWithValue("@cancelled", (object?)cancelledAt ?? DBNull.Value);
        auctionCommand.Parameters.AddWithValue("@price", startPrice);
        auctionCommand.Parameters.AddWithValue("@created", createdAt);
        await auctionCommand.ExecuteNonQueryAsync();
        return checked((int)auctionCommand.LastInsertedId);
    }

    private static async Task InsertBidAsync(
        MySqlConnection connection,
        int buyerId,
        int auctionId,
        decimal amount)
    {
        await using var command = new MySqlCommand("""
            INSERT INTO bids (amount, time, buyer_id, auction_id)
            VALUES (@amount, @time, @buyer, @auction);
            """, connection);
        command.Parameters.AddWithValue("@amount", amount);
        command.Parameters.AddWithValue("@time", DateTime.UtcNow);
        command.Parameters.AddWithValue("@buyer", buyerId);
        command.Parameters.AddWithValue("@auction", auctionId);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<WebApplication> StartApiAsync(string connectionString)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Development"
        });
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
            options.Cookie.HttpOnly = true;
            options.Cookie.IsEssential = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            options.IdleTimeout = TimeSpan.FromMinutes(30);
        });
        builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

        var app = builder.Build();
        app.UseSession();
        app.MapUserEndpoints();
        app.MapAuthEndpoints();
        app.MapAuctionEndpoints();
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

    private static async Task<List<string>> GetAuctionNamesAsync(
        HttpClient client,
        string requestUri,
        string prefix)
    {
        using var response = await client.GetAsync(requestUri);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        List<Auction>? auctions = await response.Content.ReadFromJsonAsync<List<Auction>>();
        return auctions?
            .Where(auction => auction.Name.StartsWith(prefix, StringComparison.Ordinal))
            .Select(auction => auction.Name)
            .ToList()
            ?? throw new InvalidOperationException("The API returned no auction list.");
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email,
            password = TestPassword
        });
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
