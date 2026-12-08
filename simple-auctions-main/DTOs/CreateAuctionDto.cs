namespace SimpleAuctions.DTOs;

public record CreateAuctionDto(
    string? Name,
    DateTimeOffset? StartTime,
    DateTimeOffset? EndTime,
    decimal? StartPrice,
    string? Brand,
    string? Model,
    string? Description,
    int? Year,
    string? Category);
