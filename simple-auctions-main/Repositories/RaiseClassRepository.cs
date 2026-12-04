using MySqlConnector;
using SimpleAuctions.Models;

namespace SimpleAuctions.Repositories;

public class RaiseClassRepository(IConfiguration configuration)
{
    private readonly string connectionString = configuration.GetConnectionString("AuctionDatabase")
        ?? throw new InvalidOperationException("Missing ConnectionStrings:AuctionDatabase.");

    // Läser hela prisklasstabellen sorterad på upper_bound.
    // Tabellen har ett fåtal rader och är konfiguration; en hel
    // läsning är billigare än en sökfunktion, och regeln i BidRules
    // kan testas med vilken lista som helst (utan databas).
    public async Task<List<RaiseClass>> GetAll()
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand("""
            SELECT upper_bound, min_raise
            FROM bid_raise_classes
            ORDER BY upper_bound;
            """, connection);
        await using var reader = await command.ExecuteReaderAsync();
        List<RaiseClass> classes = [];
        while (await reader.ReadAsync())
            classes.Add(new RaiseClass(reader.GetDecimal("upper_bound"), reader.GetDecimal("min_raise")));
        return classes;
    }
}
