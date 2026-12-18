namespace SimpleAuctions.DTOs;

// StartPrice is nullable (decimal?), so that a missing start price becomes null
// and can be rejected by AuctionRules.ValidateStartPrice (rule B2).
// Description is nullable (string?), so that a missing description becomes null
// and can be rejected by AuctionRules.ValidateDescription (rule B1).
// Model is nullable (string?), so that a missing model becomes null
// and can be rejected by AuctionRules.ValidateModel (rule B5).
// Year is nullable (int?), so that a missing year becomes null
// and can be rejected by AuctionRules.ValidateYear (rule B6).
public record CreateAuctionDto(string Name, DateTimeOffset? StartTime, DateTimeOffset EndTime, decimal? StartPrice, string? Description, string? Model, int? Year, string? Brand, string? Category);