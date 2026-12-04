using MySqlConnector;
using SimpleAuctions.Models;

namespace SimpleAuctions.Repositories;

public class AuctionRepository(IConfiguration configuration)
{
    private readonly string connectionString = configuration.GetConnectionString("AuctionDatabase")
        ?? throw new InvalidOperationException("Missing ConnectionStrings:AuctionDatabase.");

    private const string SelectColumns = """
        id, name, vehicle_id, start_time, end_time, start_price, seller_id, cancelled_at
        """;

    private static Auction ReadAuction(MySqlDataReader reader) => new(
        reader.GetInt32("id"),
        reader.GetString("name"),
        reader.GetInt32("vehicle_id"),
        new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("start_time"), DateTimeKind.Utc)),
        new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("end_time"), DateTimeKind.Utc)),
        reader.GetDecimal("start_price"),
        reader.GetInt32("seller_id"),
        // MySqlConnectors IsDBNull saknar string-overload -> GetOrdinal.
        reader.IsDBNull(reader.GetOrdinal("cancelled_at")) ? null
            : new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("cancelled_at"), DateTimeKind.Utc)));

    public async Task<List<Auction>> GetAll()
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            $"SELECT {SelectColumns} FROM auctions ORDER BY end_time;", connection);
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
            $"SELECT {SelectColumns} FROM auctions WHERE id = @id;", connection);
        command.Parameters.AddWithValue("@id", id);
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadAuction(reader) : null;
    }

    // Egna auktioner oavsett status (upcoming/active/ended/cancelled),
    // inkl. utan bud (krav: "Se egna auktioner, inklusive ej påbörjade
    // och avslutade med eller utan bud").
    public async Task<List<Auction>> GetBySeller(int sellerId)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            $$"""
            SELECT {{SelectColumns}} FROM auctions
            WHERE seller_id = @sellerId ORDER BY end_time;
            """, connection);
        command.Parameters.AddWithValue("@sellerId", sellerId);
        await using var reader = await command.ExecuteReaderAsync();
        List<Auction> auctions = [];
        while (await reader.ReadAsync())
            auctions.Add(ReadAuction(reader));
        return auctions;
    }

    // Auktioner som användaren har lagt bud i, oavsett status.
    public async Task<List<Auction>> GetWithBidsByBuyer(int buyerId)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(
            $$"""
            SELECT DISTINCT a.id, a.name, a.vehicle_id, a.start_time, a.end_time,
                   a.start_price, a.seller_id, a.cancelled_at
            FROM auctions a
            INNER JOIN bids b ON b.auction_id = a.id
            WHERE b.buyer_id = @buyerId
            ORDER BY a.end_time;
            """, connection);
        command.Parameters.AddWithValue("@buyerId", buyerId);
        await using var reader = await command.ExecuteReaderAsync();
        List<Auction> auctions = [];
        while (await reader.ReadAsync())
            auctions.Add(ReadAuction(reader));
        return auctions;
    }

    public async Task<Auction> Create(string name, int vehicleId, DateTimeOffset startTime,
        DateTimeOffset endTime, decimal startPrice, int sellerId)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand("""
            INSERT INTO auctions (name, vehicle_id, start_time, end_time, start_price, seller_id)
            VALUES (@name, @vehicleId, @startTime, @endTime, @startPrice, @sellerId);
            """, connection);
        command.Parameters.AddWithValue("@name", name);
        command.Parameters.AddWithValue("@vehicleId", vehicleId);
        command.Parameters.AddWithValue("@startTime", startTime.UtcDateTime);
        command.Parameters.AddWithValue("@endTime", endTime.UtcDateTime);
        command.Parameters.AddWithValue("@startPrice", startPrice);
        command.Parameters.AddWithValue("@sellerId", sellerId);
        await command.ExecuteNonQueryAsync();
        // cancelled_at sätts inte vid skapande (null = inte avbruten).
        return new Auction(checked((int)command.LastInsertedId), name, vehicleId,
            startTime.ToUniversalTime(), endTime.ToUniversalTime(), startPrice, sellerId, null);
    }

    // Admin-avbrytning (A3): endast en *pågående* auktion kan avbrytas.
    // WHERE-klausulen speglar AuctionRules.CanCancel så att även ett
    // race vid gränsen (auktionen slutar mellan kontroll och skrivning)
    // får rätt utfall: 0 påverkade rader = inte avbruten.
    public async Task<bool> Cancel(int id, DateTimeOffset nowUtc)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand("""
            UPDATE auctions SET cancelled_at = @nowUtc
            WHERE id = @id
              AND cancelled_at IS NULL
              AND start_time <= @nowUtc
              AND end_time > @nowUtc;
            """, connection);
        command.Parameters.AddWithValue("@nowUtc", nowUtc.UtcDateTime);
        command.Parameters.AddWithValue("@id", id);
        return await command.ExecuteNonQueryAsync() == 1;
    }
}
