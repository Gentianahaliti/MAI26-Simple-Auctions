namespace SimpleAuctions.Models;

// Fordonstyp med minsta tillåtna startpris per typ. En auktion över ett
// fordon i kategorin får inte ha startpris under MinStartPrice
// (valideras av applikationen, se AuctionRules.ValidateStartPrice).
public record VehicleCategory(int Id, string Name, decimal MinStartPrice);