namespace SimpleAuctions.DTOs;

public record CreateAuctionDto(string Name, DateTimeOffset? StartTime, DateTimeOffset EndTime, decimal? StartPrice);
