using SimpleAuctions.Models;

namespace SimpleAuctions.Rules;

public static class BidRules
{
    // Rule D1: the bid amount must be greater than zero (otherwise 400).
    // Rule 22: the amount may have at most two decimal places (otherwise 400).
    // Returns null when the amount is valid, otherwise an error message.
    public static string? Validate(decimal amount)
    {
        if (amount <= 0)
            return "Bid amount must be greater than zero.";
        if (decimal.Round(amount, 2) != amount)
            return "Amount must have at most two decimal places.";
        return null;
    }

    // Rule D3: The seller is not allowed to bid on their own auction.
    // Returns null when the bid is allowed, otherwise an error message.
    public static string? ValidateBidderIsNotSeller(int bidderId, int sellerId)
    {
        // The same user is both the bidder and the seller
        if (bidderId == sellerId)
            return "You cannot bid on your own auction.";

        return null;
    }

    // Rule D2: Bids can only be placed on active auctions (start_time <= now < end_time and not cancelled).
    // Returns null when the auction is active, otherwise an error message.
    public static string? ValidateAuctionIsActive(
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        DateTimeOffset? cancelledAt,
        DateTimeOffset now)
    {
        string status = AuctionRules.GetStatus(startTime, endTime, cancelledAt, now);

        return status switch
        {
            "active" => null,
            "cancelled" => "Cannot place a bid on a cancelled auction.",
            "upcoming" => "Cannot place a bid before the auction has started.",
            "ended" => "Cannot place a bid on an auction that has already ended.",
            _ => "Auction is not active."
        };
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

    // Rule 19: highest bid wins. Draw - the earliest bid wins (lowest id) 
    // Sorting is done here, so that the rule will not depend on the order of the query
    public static Bid? HighestBid(IEnumerable<Bid> bids) =>
        bids.OrderByDescending(bid => bid.Amount).ThenBy(bid => bid.Id).FirstOrDefault();
}
