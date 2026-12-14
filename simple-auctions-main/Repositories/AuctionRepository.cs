using MySqlConnector;
using SimpleAuctions.Models;

namespace SimpleAuctions.Repositories;

public class AuctionRepository(IConfiguration configuration)
{
    private readonly string connectionString = configuration.GetConnectionString("AuctionDatabase")
        ?? throw new InvalidOperationException("Missing ConnectionStrings:AuctionDatabase.");

    public async Task<List<Auction>> GetAll(string sort = "newest", string? status = null)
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

        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            $"""
            SELECT a.id, a.name, a.end_time, a.seller_id
            FROM auctions a
            WHERE {statusFilter}
            ORDER BY {orderBy};
            """, connection);
        await using var reader = await command.ExecuteReaderAsync();
        List<Auction> auctions = [];
        while (await reader.ReadAsync())
            auctions.Add(ReadAuction(reader));
        return auctions;
    }

    public async Task<List<Auction>> GetBySeller(int sellerId)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            "SELECT id, name, end_time, seller_id FROM auctions WHERE seller_id = @seller ORDER BY id;",
            connection);
        command.Parameters.AddWithValue("@seller", sellerId);
        await using var reader = await command.ExecuteReaderAsync();
        List<Auction> auctions = [];
        while (await reader.ReadAsync())
            auctions.Add(ReadAuction(reader));
        return auctions;
    }

    public async Task<List<Auction>> GetByBidder(int bidderId)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand("""
            SELECT DISTINCT auctions.id, auctions.name, auctions.end_time, auctions.seller_id
            FROM auctions
            INNER JOIN bids ON bids.auction_id = auctions.id
            WHERE bids.buyer_id = @bidder
            ORDER BY auctions.id;
            """, connection);
        command.Parameters.AddWithValue("@bidder", bidderId);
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
        await using var command = new MySqlCommand(
            "SELECT id, name, end_time, seller_id FROM auctions WHERE id = @id;", connection);
        command.Parameters.AddWithValue("@id", id);
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadAuction(reader) : null;
    }

    // F1: markerar auktionen som avbruten. Returnerar false om auktionen inte finns.
    public async Task<bool> Cancel(int id)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            "UPDATE auctions SET cancelled_at = UTC_TIMESTAMP(6) WHERE id = @id;", connection);
        command.Parameters.AddWithValue("@id", id);
        return await command.ExecuteNonQueryAsync() > 0;
    }

    public async Task<Auction> Create(string name, DateTimeOffset endTime, int sellerId)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand("""
            INSERT INTO auctions (name, end_time, seller_id) VALUES (@name, @end, @seller);
            """, connection);
        command.Parameters.AddWithValue("@name", name);
        command.Parameters.AddWithValue("@end", endTime.UtcDateTime);
        command.Parameters.AddWithValue("@seller", sellerId);
        await command.ExecuteNonQueryAsync();
        return new Auction(checked((int)command.LastInsertedId), name, endTime.ToUniversalTime(), sellerId);
    }

    private static Auction ReadAuction(MySqlDataReader reader) => new(
        reader.GetInt32("id"), reader.GetString("name"),
        new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("end_time"), DateTimeKind.Utc)),
        reader.GetInt32("seller_id"));
}
