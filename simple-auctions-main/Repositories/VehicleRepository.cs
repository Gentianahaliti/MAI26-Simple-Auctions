using MySqlConnector;
using SimpleAuctions.Models;

namespace SimpleAuctions.Repositories;

public class VehicleRepository(IConfiguration configuration)
{
    private readonly string connectionString = configuration.GetConnectionString("AuctionDatabase")
        ?? throw new InvalidOperationException("Missing ConnectionStrings:AuctionDatabase.");

    public async Task<Vehicle?> GetById(int id)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            """
            SELECT id, brand, model, description, year, vehicle_category_id
            FROM vehicles WHERE id = @id;
            """, connection);
        command.Parameters.AddWithValue("@id", id);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            return null;
        return new Vehicle(
            reader.GetInt32("id"),
            reader.GetString("brand"),
            reader.GetString("model"),
            reader.GetString("description"),
            reader.GetInt32("year"),
            reader.GetInt32("vehicle_category_id"));
    }

    public async Task<VehicleCategory?> GetCategory(int id)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            """
            SELECT id, name, min_start_price
            FROM vehicle_categories WHERE id = @id;
            """, connection);
        command.Parameters.AddWithValue("@id", id);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            return null;
        return new VehicleCategory(
            reader.GetInt32("id"),
            reader.GetString("name"),
            reader.GetDecimal("min_start_price"));
    }

    public async Task<List<VehicleCategory>> GetAllCategories()
    {
        var categories = new List<VehicleCategory>();
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            """
            SELECT id, name, min_start_price
            FROM vehicle_categories ORDER BY name;
            """, connection);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            categories.Add(new VehicleCategory(
                reader.GetInt32("id"),
                reader.GetString("name"),
                reader.GetDecimal("min_start_price")));
        return categories;
    }

    // Ett fordon får i högst en auktion (uq_auctions_vehicle).
    public async Task<bool> IsAuctioned(int vehicleId)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            "SELECT 1 FROM auctions WHERE vehicle_id = @vehicleId LIMIT 1;", connection);
        command.Parameters.AddWithValue("@vehicleId", vehicleId);
        return await command.ExecuteScalarAsync() is not null;
    }

    public async Task<Vehicle> Create(string brand, string model, string description, int year, int categoryId)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            """
            INSERT INTO vehicles (brand, model, description, year, vehicle_category_id)
            VALUES (@brand, @model, @description, @year, @categoryId);
            SELECT LAST_INSERT_ID();
            """, connection);
        command.Parameters.AddWithValue("@brand", brand);
        command.Parameters.AddWithValue("@model", model);
        command.Parameters.AddWithValue("@description", description);
        command.Parameters.AddWithValue("@year", year);
        command.Parameters.AddWithValue("@categoryId", categoryId);
        var id = (int)(await command.ExecuteScalarAsync() ?? throw new InvalidOperationException("Failed to retrieve new vehicle id."));
        return new Vehicle(id, brand, model, description, year, categoryId);
    }
}