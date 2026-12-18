using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SimpleAuctions.Models;
using SimpleAuctions.Repositories;
using SimpleAuctions.Rules;

namespace simple_auctions_main.Tests;

public class AuctionApiTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public AuctionApiTests(WebApplicationFactory<Program> factory)
    {
        var customFactory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<UserRepository>();
                services.RemoveAll<AuctionRepository>();
                services.AddSingleton<UserRepository, FakeUserRepository>();
                services.AddSingleton<AuctionRepository, FakeAuctionRepository>();
            });
        });

        _client = customFactory.CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = true
        });
    }

    private async Task AuthenticateAsync()
    {
        var email = $"test_{Guid.NewGuid():N}@example.com";
        var password = "TestPassword123!";

        var registerRes = await _client.PostAsJsonAsync("/api/users", new { email, password });
        registerRes.EnsureSuccessStatusCode();

        var loginRes = await _client.PostAsJsonAsync("/api/auth/login", new { email, password });
        loginRes.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task PostAuction_WithoutStartTime_ReturnsBadRequest()
    {
        await AuthenticateAsync();
        var endTime = DateTimeOffset.UtcNow.AddDays(2);

        var response = await _client.PostAsJsonAsync("/api/auctions", new
        {
            name = "Test Auction",
            endTime
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PostAuction_StartTimeAfterEndTime_ReturnsBadRequest()
    {
        await AuthenticateAsync();
        var startTime = DateTimeOffset.UtcNow.AddDays(3);
        var endTime = DateTimeOffset.UtcNow.AddDays(2);

        var response = await _client.PostAsJsonAsync("/api/auctions", new
        {
            name = "Test Auction",
            startTime,
            endTime
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PostAuction_StartTimeEqualToEndTime_ReturnsBadRequest()
    {
        await AuthenticateAsync();
        var time = DateTimeOffset.UtcNow.AddDays(2);

        var response = await _client.PostAsJsonAsync("/api/auctions", new
        {
            name = "Test Auction",
            startTime = time,
            endTime = time
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PostAuction_ValidStartTimeBeforeEndTime_ReturnsCreated()
    {
        await AuthenticateAsync();
        var startTime = DateTimeOffset.UtcNow.AddHours(1);
        var endTime = DateTimeOffset.UtcNow.AddDays(2);

        var response = await _client.PostAsJsonAsync("/api/auctions", new
        {
            name = "Valid Auction",
            startTime,
            endTime,
            startPrice = 10000m,
            description = "Test vehicle",
            model = "Test model",
            year = 2020,
            brand = "Volvo",
            category = "Bilar"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [InlineData("Bilar")]
    [InlineData("Yrkesfordon")]
    [InlineData("Sportbil")]
    [InlineData("Personbil")]
    public async Task PostAuction_ValidCategory_ReturnsCreated(string category)
    {
        await AuthenticateAsync();
        using var response = await _client.PostAsJsonAsync("/api/auctions", new
        {
            name = "Category test",
            startTime = DateTimeOffset.UtcNow.AddHours(1),
            endTime = DateTimeOffset.UtcNow.AddDays(1),
            startPrice = 10000m,
            description = "Test vehicle",
            model = "V70",
            year = 2020,
            brand = "Volvo",
            category
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<Auction>();
        Assert.Equal(category, result?.Category);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Motorcykel")]
    [InlineData("Sportbilar")]
    public async Task PostAuction_MissingOrInvalidCategory_ReturnsBadRequest(string? category)
    {
        await AuthenticateAsync();
        using var response = await _client.PostAsJsonAsync("/api/auctions", new
        {
            name = "Category test",
            startTime = DateTimeOffset.UtcNow.AddHours(1),
            endTime = DateTimeOffset.UtcNow.AddDays(1),
            startPrice = 10000m,
            description = "Test vehicle",
            model = "V70",
            year = 2020,
            brand = "Volvo",
            category
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        string body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Category", body);
    }

    private static IConfiguration CreateFakeConfig() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:AuctionDatabase"] = "Server=localhost;Database=fake;"
            })
            .Build();

    private sealed class FakeUserRepository()
        : UserRepository(CreateFakeConfig())
    {
        private readonly List<User> _users = [];

        public override Task<User> Create(string email, string passwordHash)
        {
            var user = new User(_users.Count + 1, email, passwordHash);
            _users.Add(user);
            return Task.FromResult(user);
        }

        public override Task<User?> GetByEmail(string email) =>
            Task.FromResult(_users.FirstOrDefault(u => u.Email == email));

        public override Task<User?> GetById(int id) =>
            Task.FromResult(_users.FirstOrDefault(u => u.Id == id));
    }

    private sealed class FakeAuctionRepository()
        : AuctionRepository(CreateFakeConfig())
    {
        public override Task<Auction> Create(
            string name, DateTimeOffset startTime, DateTimeOffset endTime, decimal startPrice,
            string brand, string model, string description, int year, string databaseCategory, int userId) =>
            Task.FromResult(new Auction(1, name, startTime, endTime, userId, null,
                VehicleCategoryRules.GetApiCategory(databaseCategory)));
    }
}