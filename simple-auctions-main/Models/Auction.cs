namespace SimpleAuctions.Models;

public record Auction(
    int Id,
    string Name,
    DateTimeOffset StartTime,
    DateTimeOffset EndTime,
    int SellerId,
    DateTimeOffset? CancelledAt = null,
    string? Category = null);
