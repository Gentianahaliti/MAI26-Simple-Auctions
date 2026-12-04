namespace SimpleAuctions.DTOs;

public record CreateAuctionDto(
    string Name,
    int VehicleId,
    DateTimeOffset StartTime,
    DateTimeOffset EndTime,
    decimal StartPrice);
