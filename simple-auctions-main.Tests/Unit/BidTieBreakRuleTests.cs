using SimpleAuctions.Models;
using SimpleAuctions.Rules;

namespace simple_auctions_main.Tests.Unit;

// Rad 19: Vid lika bud vinner det tidigaste (lägst id).
public class BidTieBreakRuleTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static Bid MakeBid(int id, decimal amount, int buyerId, int minutes = 0) =>
        new(id, amount, T0.AddMinutes(minutes), buyerId, 1);

    [Fact]
    public void TwoEqualBids_EarliestBidWins()
    {
        var winner = BidRules.HighestBid([MakeBid(10, 75000m, buyerId: 5), MakeBid(11, 75000m, buyerId: 4, minutes: 10)]);

        Assert.Equal(10, winner!.Id);
        Assert.Equal(5, winner.BuyerId);
    }

    [Fact]
    public void TwoEqualBids_EarliestWins_EvenWhenListedInReverseOrder()
    {
        var winner = BidRules.HighestBid([MakeBid(11, 75000m, buyerId: 4, minutes: 10), MakeBid(10, 75000m, buyerId: 5)]);

        Assert.Equal(10, winner!.Id);
    }

    [Fact]
    public void ThreeEqualBids_LowestIdWins()
    {
        var winner = BidRules.HighestBid([MakeBid(3, 500m, 7), MakeBid(1, 500m, 8), MakeBid(2, 500m, 9)]);

        Assert.Equal(1, winner!.Id);
    }

    [Fact]
    public void HigherAmountBeatsEarlierBid()
    {
        var winner = BidRules.HighestBid([MakeBid(1, 500m, 7), MakeBid(2, 500.01m, 8, minutes: 5)]);

        Assert.Equal(2, winner!.Id);
    }

    [Fact]
    public void TieOnlyAppliesToTheHighestAmount()
    {
        var winner = BidRules.HighestBid([MakeBid(1, 100m, 7), MakeBid(2, 200m, 8), MakeBid(3, 200m, 9), MakeBid(4, 150m, 7)]);

        Assert.Equal(2, winner!.Id);
    }

    [Fact]
    public void SingleBid_ThatBidderWins()
    {
        var winner = BidRules.HighestBid([MakeBid(1, 100m, 7)]);

        Assert.Equal(7, winner!.BuyerId);
    }

    [Fact]
    public void NoBids_NoWinner()
    {
        Assert.Null(BidRules.HighestBid([]));
    }
}
