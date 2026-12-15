using SimpleAuctions.Models;

namespace SimpleAuctions.Rules;

public static class BidRules
{
    public static string? Validate(decimal amount)
    {
        if (decimal.Round(amount, 2) != amount)
            return "Amount must have at most two decimal places.";
        return null;
    }

    // Rule D4: The first bid must be at least the start price.
    // Only used when the auction has no bids yet. Later bids are handled by rule D5.
    // Returns null when the bid is valid, otherwise an error message.
    public static string? ValidateFirstBid(decimal amount, decimal startPrice)
    {
        // A bid that is exactly the start price is allowed, so only "less than" is an error
        if (amount < startPrice)
            return $"The first bid must be at least the start price ({startPrice}).";
            
        return null;
    }

    // Rad 19: högsta budet vinner. Vid lika belopp vinner det tidigaste budet (lägst id).
    // Sorteringen görs här så att regeln inte beror på ordningen i databasfrågan.
    public static Bid? HighestBid(IEnumerable<Bid> bids) =>
        bids.OrderByDescending(bid => bid.Amount).ThenBy(bid => bid.Id).FirstOrDefault();
}
