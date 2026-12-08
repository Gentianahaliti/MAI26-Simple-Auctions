using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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
using SimpleAuctions.Rules;

namespace simple_auctions_main.Tests;

public class AuctionEndpointsTests
{
    private const string TestPassword = "E3-Test-Password-123!";
    private const string UnusedConnectionString =
        "Server=127.0.0.1;Port=3306;Database=simple_auctions;User ID=test;Password=test;";

    [Theory]
    [InlineData("Bilar", "bilar")]
    [InlineData("Personbil", "personbil")]
    [InlineData("Yrkesfordon", "yrkesfordon")]
    [InlineData("Sportbil", "sportbilar")]
    public void VehicleCategoryRulesAcceptAllowedCategories(
        string category,
        string databaseCategory)
    {
        Assert.True(VehicleCategoryRules.TryGetDatabaseCategory(category, out string actual));
        Assert.Equal(databaseCategory, actual);
        Assert.Equal(category, VehicleCategoryRules.GetApiCategory(actual));
    }

    [Theory]
    [InlineData("Bilar", "bilar", "Bilar")]
    [InlineData("Personbil", "personbil", "Personbil")]
    [InlineData("Yrkesfordon", "yrkesfordon", "Yrkesfordon")]
    [InlineData("Sportbil", "sportbilar", "Sportbil")]
    public async Task CreateAuctionCreatesVehicleWithMappedCategory(
        string category,
        string databaseCategory,
        string apiCategory)
    {
        string connectionString = GetTestConnectionString();
        await VerifyTestDatabaseAsync(connectionString);

        string prefix = $"b3-{Guid.NewGuid():N}";
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        try
        {
            int sellerId = await InsertUserAsync(connection, $"{prefix}-seller@example.test");
            await using var app = await StartApiAsync(connectionString);
            using var client = CreateClient(app);
            await LoginAsync(client, $"{prefix}-seller@example.test");

            DateTimeOffset now = DateTimeOffset.UtcNow;
            using var response = await client.PostAsJsonAsync("/api/auctions", new
            {
                name = $"{prefix}-auction",
                startTime = now,
                endTime = now.AddDays(1),
                startPrice = 10000m,
                brand = $"{prefix}-brand",
                model = "Test model",
                description = "B3 test vehicle",
                year = 2020,
                category
            });

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Auction? auction = await response.Content.ReadFromJsonAsync<Auction>();
            Assert.NotNull(auction);
            Assert.Equal(sellerId, auction.SellerId);
            Assert.Equal(apiCategory, auction.Category);

            await using var verifyCommand = new MySqlCommand("""
                SELECT vc.name, v.brand, v.model, v.description, v.year, a.vehicle_id,
                       v.vehicle_category_id
                FROM auctions a
                INNER JOIN vehicles v ON v.id = a.vehicle_id
                INNER JOIN vehicle_categories vc ON vc.id = v.vehicle_category_id
                WHERE a.id = @auction;
                """, connection);
            verifyCommand.Parameters.AddWithValue("@auction", auction.Id);
            await using var reader = await verifyCommand.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal(databaseCategory, reader.GetString("name"));
            Assert.Equal($"{prefix}-brand", reader.GetString("brand"));
            Assert.Equal("Test model", reader.GetString("model"));
            Assert.Equal("B3 test vehicle", reader.GetString("description"));
            Assert.Equal(2020, reader.GetInt32("year"));
            Assert.True(reader.GetInt32("vehicle_id") > 0);
            Assert.True(reader.GetInt32("vehicle_category_id") > 0);
        }
        finally
        {
            await DeleteTestDataAsync(connection, prefix);
        }
    }

    [Fact]
    public async Task CreateAuctionKeepsBilarAndPersonbilDistinctAndReturnsBothCategories()
    {
        string connectionString = GetTestConnectionString();
        await VerifyTestDatabaseAsync(connectionString);

        string prefix = $"b3-distinct-{Guid.NewGuid():N}";
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        try
        {
            int sellerId = await InsertUserAsync(connection, $"{prefix}-seller@example.test");
            await using var app = await StartApiAsync(connectionString);
            using var client = CreateClient(app);
            await LoginAsync(client, $"{prefix}-seller@example.test");

            Auction bilar = await CreateAuctionAsync(client, prefix, "Bilar");
            Auction personbil = await CreateAuctionAsync(client, prefix, "Personbil");
            Assert.Equal("Bilar", bilar.Category);
            Assert.Equal("Personbil", personbil.Category);
            Assert.Equal(sellerId, bilar.SellerId);
            Assert.Equal(sellerId, personbil.SellerId);

            int bilarCategoryId = await GetAuctionCategoryIdAsync(connection, bilar.Id);
            int personbilCategoryId = await GetAuctionCategoryIdAsync(connection, personbil.Id);
            Assert.NotEqual(bilarCategoryId, personbilCategoryId);

            await using var priceCommand = new MySqlCommand(
                "SELECT min_start_price FROM vehicle_categories WHERE id = @category;",
                connection);
            priceCommand.Parameters.AddWithValue("@category", personbilCategoryId);
            Assert.Equal(DBNull.Value, await priceCommand.ExecuteScalarAsync());

            using var listResponse = await client.GetAsync("/api/auctions");
            Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
            List<Auction>? auctions = await listResponse.Content.ReadFromJsonAsync<List<Auction>>();
            Assert.NotNull(auctions);
            Assert.Equal("Bilar", Assert.Single(auctions, auction => auction.Id == bilar.Id).Category);
            Assert.Equal("Personbil", Assert.Single(auctions, auction => auction.Id == personbil.Id).Category);

            using var detailResponse = await client.GetAsync($"/api/auctions/{personbil.Id}");
            Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
            using JsonDocument detail = await JsonDocument.ParseAsync(
                await detailResponse.Content.ReadAsStreamAsync());
            Assert.Equal("Personbil", detail.RootElement.GetProperty("category").GetString());
        }
        finally
        {
            await DeleteTestDataAsync(connection, prefix);
        }
    }

    [Fact]
    public async Task CreateAuctionRejectsInvalidCategory()
    {
        await using var app = await StartApiAsync(
            UnusedConnectionString,
            authenticatedUserId: 1);
        using var client = CreateClient(app);
        Dictionary<string, object?> request = CreateAuctionRequest("invalid-category");
        request["category"] = "boats";
        using var response = await client.PostAsJsonAsync("/api/auctions", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "Category must be one of: Bilar, Yrkesfordon, Sportbil, Personbil.",
            await ReadMessageAsync(response));
    }

    [Fact]
    public async Task CreateAuctionRequiresCategory()
    {
        await using var app = await StartApiAsync(
            UnusedConnectionString,
            authenticatedUserId: 1);
        using var client = CreateClient(app);
        using var response = await client.PostAsJsonAsync(
            "/api/auctions",
            CreateAuctionRequest("missing-category"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Category is required.", await ReadMessageAsync(response));
    }

    private static string GetTestConnectionString()
    {
        string? connectionString = Environment.GetEnvironmentVariable("E1_TEST_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Set E1_TEST_CONNECTION_STRING to the local E1 test database.");

        var settings = new MySqlConnectionStringBuilder(connectionString);
        if (settings.Server != "127.0.0.1" || settings.Port != 3307 || settings.Database != "simple_auctions")
            throw new InvalidOperationException("E3 tests only run against 127.0.0.1:3307/simple_auctions.");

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
            throw new InvalidOperationException("The E3 test connection did not reach the local test database.");
    }

    private static async Task<int> InsertUserAsync(MySqlConnection connection, string email)
    {
        var user = new User(0, email, "");
        string passwordHash = new PasswordHasher<User>().HashPassword(user, TestPassword);
        await using var command = new MySqlCommand("""
            INSERT INTO users (email, first_name, last_name, password_hash)
            VALUES (@email, 'E3', 'Test', @password);
            """, connection);
        command.Parameters.AddWithValue("@email", email);
        command.Parameters.AddWithValue("@password", passwordHash);
        await command.ExecuteNonQueryAsync();
        return checked((int)command.LastInsertedId);
    }

    private static async Task<int> GetAuctionCategoryIdAsync(
        MySqlConnection connection,
        int auctionId)
    {
        await using var command = new MySqlCommand("""
            SELECT v.vehicle_category_id
            FROM auctions a
            INNER JOIN vehicles v ON v.id = a.vehicle_id
            WHERE a.id = @auction;
            """, connection);
        command.Parameters.AddWithValue("@auction", auctionId);
        object? result = await command.ExecuteScalarAsync();
        return result is null
            ? throw new InvalidOperationException($"Auction {auctionId} was not found.")
            : Convert.ToInt32(result);
    }

    private static async Task<WebApplication> StartApiAsync(
        string connectionString,
        int? authenticatedUserId = null)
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
        });
        builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

        var app = builder.Build();
        app.UseSession();
        if (authenticatedUserId is int userId)
        {
            app.Use(async (context, next) =>
            {
                context.Session.SetInt32("UserId", userId);
                await next();
            });
        }
        app.MapAuthEndpoints();
        app.MapAuctionEndpoints();
        await app.StartAsync();
        return app;
    }

    private static Dictionary<string, object?> CreateAuctionRequest(string prefix) => new()
    {
        ["name"] = prefix,
        ["startTime"] = DateTimeOffset.UtcNow,
        ["endTime"] = DateTimeOffset.UtcNow.AddDays(1),
        ["startPrice"] = 10000m,
        ["brand"] = $"{prefix}-brand",
        ["model"] = "Test model",
        ["description"] = "B3 test vehicle",
        ["year"] = 2020
    };

    private static async Task<string?> ReadMessageAsync(HttpResponseMessage response)
    {
        Dictionary<string, string>? body =
            await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        return body is not null && body.TryGetValue("message", out string? message)
            ? message
            : null;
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
        using var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email,
            password = TestPassword
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<Auction> CreateAuctionAsync(
        HttpClient client,
        string prefix,
        string category)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        using var response = await client.PostAsJsonAsync("/api/auctions", new
        {
            name = $"{prefix}-{category}",
            startTime = now,
            endTime = now.AddDays(1),
            startPrice = 10000m,
            brand = $"{prefix}-{category}-brand",
            model = "Test model",
            description = "B3 test vehicle",
            year = 2020,
            category
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Auction? auction = await response.Content.ReadFromJsonAsync<Auction>();
        return auction ?? throw new InvalidOperationException("The created auction response was empty.");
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
