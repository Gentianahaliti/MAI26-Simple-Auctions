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

    // Rad 19: högsta budet vinner. Vid lika belopp vinner det tidigaste budet (lägst id).
    // Sorteringen görs här så att regeln inte beror på ordningen i databasfrågan.
    public static Bid? HighestBid(IEnumerable<Bid> bids) =>
        bids.OrderByDescending(bid => bid.Amount).ThenBy(bid => bid.Id).FirstOrDefault();
}
