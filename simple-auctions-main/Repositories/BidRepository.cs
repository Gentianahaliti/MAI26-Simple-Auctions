using MySqlConnector;
using SimpleAuctions.Models;
using SimpleAuctions.Rules;

namespace SimpleAuctions.Repositories;

public class BidRepository(IConfiguration configuration, RaiseClassRepository raiseClasses)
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

        // Transaktion: kontroll och sparande av budet sker atomart, så
        // att samtidiga bud inte kan båda godkännas mot samma tillstånd
        // (Regler: "Budet kontrolleras och sparas i en transaktion, så
        // att samtidiga bud hanteras korrekt").
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            // Lås auktionsraden exklusivt (FOR UPDATE): alla bud mot
            // samma auktion köar här och blir serialiserade. Låset tas
            // i samma ordning i varje transaktion, så ingen dead-lock
            // uppstår mellan budtransaktioner. Endast en rad kan matcha,
            // så ExecuteScalar vore tillräckligt för id – men vi vill
            // samtidigt ha start_time/end_time/cancelled_at (B7),
            // seller_id (B8) och start_price (B4), läs därför med
            // reader i samma låsande SELECT.
            DateTimeOffset startTime, endTime;
            bool cancelled;
            int sellerId;
            decimal startPrice;
            await using (var command = new MySqlCommand("""
                SELECT id, start_time, end_time, cancelled_at, seller_id, start_price
                FROM auctions WHERE id = @id FOR UPDATE;
                """, connection, transaction))
            {
                command.Parameters.AddWithValue("@id", auctionId);
                await using var reader = await command.ExecuteReaderAsync();
                if (!await reader.ReadAsync())
                    return (null, "Auktionen hittades inte.", false);
                startTime = new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("start_time"), DateTimeKind.Utc));
                endTime = new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("end_time"), DateTimeKind.Utc));
                // GetOrdinal: MySqlConnector saknar IsDBNull(string)-overload.
                cancelled = !reader.IsDBNull(reader.GetOrdinal("cancelled_at"));
                sellerId = reader.GetInt32("seller_id");
                startPrice = reader.GetDecimal("start_price");
            }

            // Läs det högsta budet med LOCK IN SHARE MODE – en låsande
            // läsning som alltid ser det senaste commitade budet, så
            // att ett bud som commitats strax före oss tas med i
            // höjningskontrollen.
            decimal? highest;
            await using (var highestCommand = new MySqlCommand("""
                SELECT MAX(amount) FROM bids WHERE auction_id = @auction
                LOCK IN SHARE MODE;
                """, connection, transaction))
            {
                highestCommand.Parameters.AddWithValue("@auction", auctionId);
                object? value = await highestCommand.ExecuteScalarAsync();
                highest = value is null or DBNull ? null : Convert.ToDecimal(value);
            }

            // Validering mot budreglerna, i specifik ordning:
            //  B7  pågående – ValidateTiming mot den låsta raden, så
            //      gränsfall vid start/sluttid inte kan race:a;
            //  B8  säljare kan inte budge – ValidateSelfBid;
            //  B1/B2  belopp – Validate (positivt, 2 decimaler);
            //  B4  första bud >= startpris – ValidateFirstBid (endast
            //      när inget bud finns); annars B5: minst högsta bud +
            //      minsta höjning enligt bid_raise_classes (ValidateRaise).
            // Tabellen hämtas från databasen via RaiseClassRepository.
            List<RaiseClass> classes = await raiseClasses.GetAll();
            var now = DateTimeOffset.UtcNow;
            string? error = BidRules.ValidateTiming(now, startTime, endTime, cancelled)
                ?? BidRules.ValidateSelfBid(sellerId == buyerId)
                ?? BidRules.Validate(amount)
                ?? (highest is null ? BidRules.ValidateFirstBid(amount, startPrice) : null)
                ?? BidRules.ValidateRaise(amount, highest, classes);
            if (error is not null)
                return (null, error, true);

            await using var insert = new MySqlCommand("""
                INSERT INTO bids (amount, time, buyer_id, auction_id)
                VALUES (@amount, @time, @buyer, @auction);
                """, connection, transaction);
            insert.Parameters.AddWithValue("@amount", amount);
            insert.Parameters.AddWithValue("@time", now.UtcDateTime);
            insert.Parameters.AddWithValue("@buyer", buyerId);
            insert.Parameters.AddWithValue("@auction", auctionId);
            await insert.ExecuteNonQueryAsync();

            await transaction.CommitAsync();
            return (new Bid(checked((int)insert.LastInsertedId), amount, now, buyerId, auctionId), null, true);
        }
        catch
        {
            // Vid fel rullas transaktionen tillbaka: antingen sparas
            // hela budet eller inget.
            await transaction.RollbackAsync();
            throw;
        }
    }
}
