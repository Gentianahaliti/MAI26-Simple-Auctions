using MySqlConnector;
using SimpleAuctions.Models;
using SimpleAuctions.Rules;

namespace SimpleAuctions.Repositories;

public class AuctionRepository(IConfiguration configuration)
{
    private readonly string connectionString = configuration.GetConnectionString("AuctionDatabase")
        ?? throw new InvalidOperationException("Missing ConnectionStrings:AuctionDatabase");

    public async Task<List<Auction>> GetAll(
        string sort = "newest",
        string? status = null,
        string? category = null)
    {
        string orderBy = sort switch
        {
            "newest" => "a.created_at DESC, a.id ASC",
            "endingSoon" => "a.end_time ASC, a.id ASC",
            "priceLow" => "COALESCE((SELECT MAX(b.amount) FROM bids b WHERE b.auction_id = a.id), a.start_price) ASC, a.id ASC",
            "priceHigh" => "COALESCE((SELECT MAX(b.amount) FROM bids b WHERE b.auction_id = a.id), a.start_price) DESC, a.id ASC",
            "mostBids" => "(SELECT COUNT(*) FROM bids b WHERE b.auction_id = a.id) DESC, a.id ASC",
            _ => throw new ArgumentOutOfRangeException(nameof(sort), sort, "Unknown sort option.")
        };
        string statusFilter = (status ?? "active") switch
        {
            "active" => "a.cancelled_at IS NULL AND a.start_time <= UTC_TIMESTAMP(6) AND a.end_time > UTC_TIMESTAMP(6)",
            "upcoming" => "a.cancelled_at IS NULL AND a.start_time > UTC_TIMESTAMP(6)",
            "ended" => "a.cancelled_at IS NULL AND a.start_time <= UTC_TIMESTAMP(6) AND a.end_time <= UTC_TIMESTAMP(6)",
            "cancelled" => "a.cancelled_at IS NOT NULL",
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown auction status.")
        };
        string categoryFilter = "";
        string? databaseCategory = null;
        if (!string.IsNullOrWhiteSpace(category))
        {
            if (!VehicleCategoryRules.TryGetDatabaseCategory(category, out databaseCategory))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(category),
                    category,
                    "Unknown vehicle category.");
            }
            categoryFilter = " AND vc.name = @category";
        }

        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            $"""
            SELECT a.id, a.name, a.start_time, a.end_time, a.seller_id, a.cancelled_at, vc.name AS category_name
            FROM auctions a
            INNER JOIN vehicles v ON v.id = a.vehicle_id
            INNER JOIN vehicle_categories vc ON vc.id = v.vehicle_category_id
            WHERE {statusFilter}{categoryFilter}
            ORDER BY {orderBy};
            """, connection);
        if (databaseCategory is not null)
        {
            command.Parameters.AddWithValue("@category", databaseCategory);
        }
        await using var reader = await command.ExecuteReaderAsync();
        List<Auction> auctions = [];
        while (await reader.ReadAsync())
            auctions.Add(ReadAuction(reader));
        return auctions;
    }

    public virtual async Task<List<Auction>> GetBySeller(int sellerId)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            """
            SELECT a.id, a.name, a.start_time, a.end_time, a.seller_id, a.cancelled_at, vc.name AS category_name
            FROM auctions a
            INNER JOIN vehicles v ON v.id = a.vehicle_id
            INNER JOIN vehicle_categories vc ON vc.id = v.vehicle_category_id
            WHERE a.seller_id = @seller ORDER BY a.id;
            """,
            connection);
        command.Parameters.AddWithValue("@seller", sellerId);
        await using var reader = await command.ExecuteReaderAsync();
        List<Auction> auctions = [];
        while (await reader.ReadAsync())
            auctions.Add(ReadAuction(reader));
        return auctions;
    }

    public virtual async Task<List<Auction>> GetByBidder(int bidderId)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand("""
            SELECT DISTINCT auctions.id, auctions.name, auctions.start_time, auctions.end_time, auctions.seller_id, auctions.cancelled_at, vc.name AS category_name
            FROM auctions
            INNER JOIN bids ON bids.auction_id = auctions.id
            INNER JOIN vehicles v ON v.id = auctions.vehicle_id
            INNER JOIN vehicle_categories vc ON vc.id = v.vehicle_category_id
            WHERE bids.buyer_id = @bidder
            ORDER BY auctions.id;
            """, connection);
        command.Parameters.AddWithValue("@bidder", bidderId);
        await using var reader = await command.ExecuteReaderAsync();
        List<Auction> auctions = [];
        while (await reader.ReadAsync())
        {
            auctions.Add(ReadAuction(reader));
        }
        return auctions;
    }

    public async Task<Auction?> GetById(int id)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            """
            SELECT a.id, a.name, a.start_time, a.end_time, a.seller_id, a.cancelled_at, vc.name AS category_name
            FROM auctions a
            INNER JOIN vehicles v ON v.id = a.vehicle_id
            INNER JOIN vehicle_categories vc ON vc.id = v.vehicle_category_id
            WHERE a.id = @id;
            """, connection);
        command.Parameters.AddWithValue("@id", id);
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadAuction(reader) : null;
    }

    // F1/F2: markerar auktionen som avbruten om den får avbrytas (se AuctionRules.CanBeCancelled).
    // Läsning och uppdatering sker i en transaktion med radlås så att två samtidiga avbrott inte krockar.
    public async Task<CancelResult> Cancel(int id, DateTimeOffset now)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        DateTimeOffset endTime;
        DateTimeOffset? cancelledAt;
        await using (var select = new MySqlCommand(
            "SELECT end_time, cancelled_at FROM auctions WHERE id = @id FOR UPDATE;", connection, transaction))
        {
            select.Parameters.AddWithValue("@id", id);
            await using var reader = await select.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) return CancelResult.NotFound;
            endTime = new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("end_time"), DateTimeKind.Utc));
            cancelledAt = reader.IsDBNull(reader.GetOrdinal("cancelled_at")) ? null
                : new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("cancelled_at"), DateTimeKind.Utc));
        }

        if (!AuctionRules.CanBeCancelled(endTime, cancelledAt, now))
            return CancelResult.NotCancellable;

        await using (var update = new MySqlCommand(
            "UPDATE auctions SET cancelled_at = @now WHERE id = @id;", connection, transaction))
        {
            update.Parameters.AddWithValue("@id", id);
            update.Parameters.AddWithValue("@now", now.UtcDateTime);
            await update.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
        return CancelResult.Cancelled;
    }

    public virtual async Task<Auction> Create(
        string name, DateTimeOffset startTime, DateTimeOffset endTime, decimal startPrice,
        string brand, string model, string description, int year, string databaseCategory, int sellerId)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var categoryCommand = new MySqlCommand(
            "SELECT id FROM vehicle_categories WHERE name = @category;", connection, transaction);
        categoryCommand.Parameters.AddWithValue("@category", databaseCategory);
        object? categoryId = await categoryCommand.ExecuteScalarAsync();
        if (categoryId is null)
            throw new InvalidOperationException($"Vehicle category '{databaseCategory}' is missing from the database.");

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

        await using var command = new MySqlCommand("""
            INSERT INTO auctions (name, vehicle_id, start_time, end_time, start_price, seller_id)
            VALUES (@name, @vehicle, @start, @end, @startPrice, @seller);
            """, connection, transaction);
        command.Parameters.AddWithValue("@name", name);
        command.Parameters.AddWithValue("@vehicle", vehicleCommand.LastInsertedId);
        command.Parameters.AddWithValue("@start", startTime.UtcDateTime);
        command.Parameters.AddWithValue("@end", endTime.UtcDateTime);
        command.Parameters.AddWithValue("@startPrice", startPrice);
        command.Parameters.AddWithValue("@seller", sellerId);
        await command.ExecuteNonQueryAsync();
        int id = checked((int)command.LastInsertedId);
        await transaction.CommitAsync();
        return new Auction(id, name, startTime.ToUniversalTime(), endTime.ToUniversalTime(),
            sellerId, null, VehicleCategoryRules.GetApiCategory(databaseCategory));
    }

    private static Auction ReadAuction(MySqlDataReader reader) => new(
    reader.GetInt32("id"),
    reader.GetString("name"),
    new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("start_time"), DateTimeKind.Utc)),
    new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("end_time"), DateTimeKind.Utc)),
    reader.GetInt32("seller_id"),
    reader.IsDBNull(reader.GetOrdinal("cancelled_at"))
        ? null
        : new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("cancelled_at"), DateTimeKind.Utc)),
    VehicleCategoryRules.GetApiCategory(reader.GetString("category_name")));
}
public enum CancelResult { Cancelled, NotFound, NotCancellable }
