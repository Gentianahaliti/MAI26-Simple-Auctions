namespace SimpleAuctions.Models;

// Projektion för listendpointen: auktion + fordon + kategori +
// aktuell pris (högsta bud eller startpris) + budantal. Den härledda
// statusen beräknas i endpointen via AuctionRules.Status.
public record AuctionListRow(
    int Id, string Name,
    DateTimeOffset StartTime, DateTimeOffset EndTime, decimal StartPrice,
    int SellerId, DateTimeOffset? CancelledAt,
    string VehicleBrand, string VehicleModel, int VehicleYear, string VehicleDescription,
    int CategoryId, string? CategoryName,
    decimal CurrentPrice, int BidCount);