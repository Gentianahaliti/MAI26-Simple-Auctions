using SimpleAuctions.Rules;

namespace simple_auctions_main.Tests;

public class AuctionRulesTests
{
    [Fact]
    public void ValidateTimes_StartBeforeEnd_ReturnsNull()
    {
        var start = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);
        var end = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        var result = AuctionRules.ValidateTimes(start, end);

        Assert.Null(result);
    }

    [Fact]
    public void ValidateTimes_StartEqualToEnd_ReturnsError()
    {
        var time = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);

        var result = AuctionRules.ValidateTimes(time, time);

        Assert.NotNull(result);
    }

    [Fact]
    public void ValidateTimes_StartAfterEnd_ReturnsError()
    {
        var start = new DateTimeOffset(2026, 12, 10, 13, 0, 0, TimeSpan.Zero);
        var end = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        var result = AuctionRules.ValidateTimes(start, end);

        Assert.NotNull(result);
    }

    [Fact]
    public void ValidateTimes_StartIsNull_ReturnsError()
    {
        var end = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        var result = AuctionRules.ValidateTimes(null, end);

        Assert.NotNull(result);
    }
}
