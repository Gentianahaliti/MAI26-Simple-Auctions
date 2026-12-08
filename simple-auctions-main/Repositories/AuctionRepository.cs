using MySqlConnector;
using SimpleAuctions.Models;
using SimpleAuctions.Rules;

namespace SimpleAuctions.Repositories;

public class AuctionRepository(IConfiguration configuration)
{
    private readonly string connectionString = configuration.GetConnectionString("AuctionDatabase")
        ?? throw new InvalidOperationException("Missing ConnectionStrings:AuctionDatabase.");

    public async Task<List<Auction>> GetAll()
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            """
            SELECT a.id, a.name, a.end_time, a.seller_id, vc.name AS category_name
            FROM auctions a
            INNER JOIN vehicles v ON v.id = a.vehicle_id
            INNER JOIN vehicle_categories vc ON vc.id = v.vehicle_category_id
            ORDER BY a.id;
            """, connection);
        await using var reader = await command.ExecuteReaderAsync();
        List<Auction> auctions = [];
        while (await reader.ReadAsync())
            auctions.Add(ReadAuction(reader));
        return auctions;
    }

    public async Task<Auction?> GetById(int id)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand("""
            SELECT a.id, a.name, a.end_time, a.seller_id, vc.name AS category_name
            FROM auctions a
            INNER JOIN vehicles v ON v.id = a.vehicle_id
            INNER JOIN vehicle_categories vc ON vc.id = v.vehicle_category_id
            WHERE a.id = @id;
            """, connection);
        command.Parameters.AddWithValue("@id", id);
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadAuction(reader) : null;
    }

    public async Task<Auction> Create(
        string name,
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        decimal startPrice,
        string brand,
        string model,
        string description,
        int year,
        string databaseCategory,
        int sellerId)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        await using var transaction = await connection.BeginTransactionAsync();

        await using var categoryCommand = new MySqlCommand(
            "SELECT id FROM vehicle_categories WHERE name = @category;",
            connection,
            transaction);
        categoryCommand.Parameters.AddWithValue("@category", databaseCategory);
        object? categoryResult = await categoryCommand.ExecuteScalarAsync();
        if (categoryResult is null)
            throw new InvalidOperationException(
                $"Vehicle category '{databaseCategory}' is missing from vehicle_categories.");
        int categoryId = Convert.ToInt32(categoryResult);

        await using var vehicleCommand = new MySqlCommand("""
            INSERT INTO vehicles (brand, model, description, year, vehicle_category_id)
            VALUES (@brand, @model, @description, @year, @category);
            """, connection, transaction);
        vehicleCommand.Parameters.AddWithValue("@brand", brand);
        vehicleCommand.Parameters.AddWithValue("@model", model);
        vehicleCommand.Parameters.AddWithValue("@description", description);
        vehicleCommand.Parameters.AddWithValue("@year", year);
        vehicleCommand.Parameters.AddWithValue("@category", categoryId);
        await vehicleCommand.ExecuteNonQueryAsync();
        int vehicleId = checked((int)vehicleCommand.LastInsertedId);

        await using var auctionCommand = new MySqlCommand("""
            INSERT INTO auctions
                (name, vehicle_id, start_time, end_time, start_price, seller_id)
            VALUES
                (@name, @vehicle, @start, @end, @price, @seller);
            """, connection, transaction);
        auctionCommand.Parameters.AddWithValue("@name", name);
        auctionCommand.Parameters.AddWithValue("@vehicle", vehicleId);
        auctionCommand.Parameters.AddWithValue("@start", startTime.UtcDateTime);
        auctionCommand.Parameters.AddWithValue("@end", endTime.UtcDateTime);
        auctionCommand.Parameters.AddWithValue("@price", startPrice);
        auctionCommand.Parameters.AddWithValue("@seller", sellerId);
        await auctionCommand.ExecuteNonQueryAsync();

        int auctionId = checked((int)auctionCommand.LastInsertedId);
        await transaction.CommitAsync();
        return new Auction(
            auctionId,
            name,
            endTime.ToUniversalTime(),
            sellerId,
            VehicleCategoryRules.GetApiCategory(databaseCategory));
    }

    private static Auction ReadAuction(MySqlDataReader reader) => new(
        reader.GetInt32("id"),
        reader.GetString("name"),
        new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("end_time"), DateTimeKind.Utc)),
        reader.GetInt32("seller_id"),
        VehicleCategoryRules.GetApiCategory(reader.GetString("category_name")));
}
