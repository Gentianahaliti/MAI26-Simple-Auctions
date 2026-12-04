namespace SimpleAuctions.Models;

// CancelledAt: tidpunkten auktionen avbröts (null = inte avbruten).
// Kolumnen cancelled_at finns i databasschemat (se script.sql);
// statusen "avbruten" härleds ur fältet och lagras inte separat.
public record Auction(int Id, string Name, DateTimeOffset EndTime, int SellerId, DateTimeOffset? CancelledAt);
