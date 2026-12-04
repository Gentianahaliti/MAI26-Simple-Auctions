using Microsoft.Extensions.Configuration;
using MySqlConnector;
using SimpleAuctions.Repositories;

namespace simple_auctions_main.Tests;

public class AuctionRepositoryTests
{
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

    private static string GetTestConnectionString()
    {
        string? connectionString = Environment.GetEnvironmentVariable("E1_TEST_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Set E1_TEST_CONNECTION_STRING to the local E1 test database.");

        var settings = new MySqlConnectionStringBuilder(connectionString);
        if (settings.Server != "127.0.0.1" || settings.Port != 3307 || settings.Database != "simple_auctions")
            throw new InvalidOperationException("E1 tests only run against 127.0.0.1:3307/simple_auctions.");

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
            throw new InvalidOperationException("The E1 test connection did not reach the local test database.");
    }

    private static async Task<int> InsertUserAsync(MySqlConnection connection, string email)
    {
        await using var command = new MySqlCommand("""
            INSERT INTO users (email, first_name, last_name, password_hash)
            VALUES (@email, 'E1', 'Test', 'test');
            """, connection);
        command.Parameters.AddWithValue("@email", email);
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

    private static async Task InsertAuctionAsync(
        MySqlConnection connection,
        string prefix,
        string name,
        int sellerId,
        int categoryId,
        DateTime createdAt,
        DateTime startTime,
        DateTime endTime,
        DateTime? cancelledAt = null)
    {
        string auctionName = $"{prefix}-{name}";
        await using var vehicleCommand = new MySqlCommand("""
            INSERT INTO vehicles (brand, model, description, year, vehicle_category_id)
            VALUES (@brand, 'Test model', 'E1 test vehicle', 2020, @category);
            """, connection);
        vehicleCommand.Parameters.AddWithValue("@brand", auctionName);
        vehicleCommand.Parameters.AddWithValue("@category", categoryId);
        await vehicleCommand.ExecuteNonQueryAsync();
        int vehicleId = checked((int)vehicleCommand.LastInsertedId);

        await using var auctionCommand = new MySqlCommand("""
            INSERT INTO auctions
                (name, vehicle_id, start_time, end_time, start_price, seller_id, cancelled_at, created_at)
            VALUES
                (@name, @vehicle, @start, @end, 10000.00, @seller, @cancelled, @created);
            """, connection);
        auctionCommand.Parameters.AddWithValue("@name", auctionName);
        auctionCommand.Parameters.AddWithValue("@vehicle", vehicleId);
        auctionCommand.Parameters.AddWithValue("@start", startTime);
        auctionCommand.Parameters.AddWithValue("@end", endTime);
        auctionCommand.Parameters.AddWithValue("@seller", sellerId);
        auctionCommand.Parameters.AddWithValue("@cancelled", (object?)cancelledAt ?? DBNull.Value);
        auctionCommand.Parameters.AddWithValue("@created", createdAt);
        await auctionCommand.ExecuteNonQueryAsync();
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
