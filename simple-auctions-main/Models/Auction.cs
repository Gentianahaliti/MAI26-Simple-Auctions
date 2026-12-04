namespace SimpleAuctions.Models;

// Auktion över ett fordon, med explicit fönster [StartTime, EndTime).
// Status härleds, ej lagrad (AuctionRules.Status):
//   CancelledAt is not null -> cancelled
//   now <  StartTime       -> upcoming (ej påbörjad)
//   now >= EndTime         -> ended
//   annars                 -> active
// StartPrice: lägre gräns för första budet (B4) och utgångspris så
// länge inga bud lagts.
public record Auction(
    int Id, string Name, int VehicleId,
    DateTimeOffset StartTime, DateTimeOffset EndTime, decimal StartPrice,
    int SellerId, DateTimeOffset? CancelledAt);
