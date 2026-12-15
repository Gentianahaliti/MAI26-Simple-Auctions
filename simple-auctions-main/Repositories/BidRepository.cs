using MySqlConnector;
using SimpleAuctions.Models;
using SimpleAuctions.Rules;

namespace SimpleAuctions.Repositories;

public class BidRepository(IConfiguration configuration)
{
    private readonly string connectionString = configuration.GetConnectionString("AuctionDatabase")
        ?? throw new InvalidOperationException("Missing ConnectionStrings:AuctionDatabase.");

    public async Task<List<Bid>> GetByAuction(int auctionId)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand("""
            SELECT id, amount, time, buyer_id, auction_id FROM bids
            WHERE auction_id = @auction ORDER BY amount DESC, id;
            """, connection);
        command.Parameters.AddWithValue("@auction", auctionId);
        await using var reader = await command.ExecuteReaderAsync();
        List<Bid> bids = [];
        while (await reader.ReadAsync())
            bids.Add(new Bid(reader.GetInt32("id"), reader.GetDecimal("amount"),
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("time"), DateTimeKind.Utc)),
                reader.GetInt32("buyer_id"), reader.GetInt32("auction_id")));
        return bids;
    }

    public async Task<(Bid? Bid, string? Error, bool Found)> Create(int auctionId, decimal amount, int buyerId)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        // Read auction details (start_price for D4, and times/cancelled_at for D2). Also tells if the auction exists.
        decimal startPrice;
        DateTimeOffset startTime;
        DateTimeOffset endTime;
        DateTimeOffset? cancelledAt;

        await using (var command = new MySqlCommand(
            "SELECT start_price, start_time, end_time, cancelled_at FROM auctions WHERE id = @id;", connection))
        {
            command.Parameters.AddWithValue("@id", auctionId);
            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
                return (null, "Auction not found.", false);

            startPrice = reader.GetDecimal("start_price");
            startTime = new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("start_time"), DateTimeKind.Utc));
            endTime = new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("end_time"), DateTimeKind.Utc));
            int cancelledOrdinal = reader.GetOrdinal("cancelled_at");
            cancelledAt = await reader.IsDBNullAsync(cancelledOrdinal)
                ? null
                : new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime(cancelledOrdinal), DateTimeKind.Utc));
        }

        // Rule D2: bids are only allowed while the auction is active
        string? activeError = BidRules.ValidateAuctionIsActive(startTime, endTime, cancelledAt, DateTimeOffset.UtcNow);
        if (activeError is not null)
            return (null, activeError, true);
        string? error = BidRules.Validate(amount);
        if (error is not null)
            return (null, error, true);
            
        // Rule D4: count the bids that the auction already has
        int numberOfBids;
        await using (var countCommand = new MySqlCommand(
            "SELECT COUNT(*) FROM bids WHERE auction_id = @id;", connection))
        {
            countCommand.Parameters.AddWithValue("@id", auctionId);
            object? countResult = await countCommand.ExecuteScalarAsync();
            numberOfBids = Convert.ToInt32(countResult);
        }

        // Rule D4: if this is the first bid, it must be at least the start price
        if (numberOfBids == 0)
        {
            string? firstBidError = BidRules.ValidateFirstBid(amount, startPrice);
            if (firstBidError is not null)
                return (null, firstBidError, true);
        }

        var now = DateTimeOffset.UtcNow;
        await using var insert = new MySqlCommand("""
            INSERT INTO bids (amount, time, buyer_id, auction_id)
            VALUES (@amount, @time, @buyer, @auction);
            """, connection);
        insert.Parameters.AddWithValue("@amount", amount);
        insert.Parameters.AddWithValue("@time", now.UtcDateTime);
        insert.Parameters.AddWithValue("@buyer", buyerId);
        insert.Parameters.AddWithValue("@auction", auctionId);
        await insert.ExecuteNonQueryAsync();
        var bid = new Bid(checked((int)insert.LastInsertedId), amount, now, buyerId, auctionId);
        return (bid, null, true);
    }
}
