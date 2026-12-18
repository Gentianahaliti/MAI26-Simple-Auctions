using Microsoft.Extensions.Configuration;
using MySqlConnector;
using SimpleAuctions.Repositories;

namespace simple_auctions_main.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("Rule", "B3")]
[Collection(DatabaseTestCollection.Name)]
public class VehicleCategoryIntegrationTests
{
    [Theory]
    [InlineData("Bilar", "bilar")]
    [InlineData("Yrkesfordon", "yrkesfordon")]
    [InlineData("Sportbil", "sportbilar")]
    [InlineData("Personbil", "personbil")]
    public async Task CreatePersistsSelectedCategory(string apiCategory, string databaseCategory)
    {
        string connectionString = TestDatabaseConnection.GetConnectionString(
            Environment.GetEnvironmentVariable("E1_TEST_CONNECTION_STRING"),
            Environment.GetEnvironmentVariable("E1_ALLOW_REMOTE_TEST_DATABASE"));
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        string email = $"b3-{Guid.NewGuid():N}@example.test";
        int sellerId = 0;
        int auctionId = 0;
        int vehicleId = 0;

        try
        {
            await using var user = new MySqlCommand(
                "INSERT INTO users (email, password_hash) VALUES (@email, 'test');", connection);
            user.Parameters.AddWithValue("@email", email);
            await user.ExecuteNonQueryAsync();
            sellerId = checked((int)user.LastInsertedId);

            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:AuctionDatabase"] = connectionString
            }).Build();
            var repository = new AuctionRepository(configuration);
            var start = DateTimeOffset.UtcNow.AddMinutes(-1);
            var auction = await repository.Create("B3 category test", start, start.AddDays(1), 10000m,
                "Volvo", "V70", "Test vehicle", 2020, databaseCategory, sellerId);
            auctionId = auction.Id;

            await using var command = new MySqlCommand("""
                SELECT v.id, vc.name, v.brand, v.model, v.description, v.year
                FROM auctions a
                JOIN vehicles v ON v.id = a.vehicle_id
                JOIN vehicle_categories vc ON vc.id = v.vehicle_category_id
                WHERE a.id = @id;
                """, connection);
            command.Parameters.AddWithValue("@id", auctionId);
            await using (var reader = await command.ExecuteReaderAsync())
            {
                Assert.True(await reader.ReadAsync());
                vehicleId = reader.GetInt32("id");
                Assert.Equal(databaseCategory, reader.GetString("name"));
                Assert.Equal("Volvo", reader.GetString("brand"));
                Assert.Equal("V70", reader.GetString("model"));
                Assert.Equal("Test vehicle", reader.GetString("description"));
                Assert.Equal(2020, reader.GetInt32("year"));
            }

            Assert.Equal(apiCategory, auction.Category);
            Assert.Equal(apiCategory, (await repository.GetById(auctionId))?.Category);
            Assert.Contains(await repository.GetBySeller(sellerId), item => item.Id == auctionId && item.Category == apiCategory);
        }
        finally
        {
            if (auctionId != 0)
            {
                if (vehicleId == 0)
                {
                    await using var findVehicle = new MySqlCommand(
                        "SELECT vehicle_id FROM auctions WHERE id = @id;", connection);
                    findVehicle.Parameters.AddWithValue("@id", auctionId);
                    var result = await findVehicle.ExecuteScalarAsync();
                    if (result is not null)
                        vehicleId = Convert.ToInt32(result);
                }
                await using var delete = new MySqlCommand(
                    "DELETE FROM auctions WHERE id = @id;", connection);
                delete.Parameters.AddWithValue("@id", auctionId);
                await delete.ExecuteNonQueryAsync();
            }
            if (vehicleId != 0)
            {
                await using var delete = new MySqlCommand(
                    "DELETE FROM vehicles WHERE id = @id;", connection);
                delete.Parameters.AddWithValue("@id", vehicleId);
                await delete.ExecuteNonQueryAsync();
            }
            if (sellerId != 0)
            {
                await using var delete = new MySqlCommand(
                    "DELETE FROM users WHERE id = @id;", connection);
                delete.Parameters.AddWithValue("@id", sellerId);
                await delete.ExecuteNonQueryAsync();
            }
        }
    }
}
