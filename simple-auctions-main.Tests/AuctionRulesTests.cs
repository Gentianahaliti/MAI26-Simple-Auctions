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
     [Fact]
    public void GetStatus_BeforeStartTime_ReturnsUpcoming()
    {
        var start = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);
        var end = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        var now = new DateTimeOffset(2026, 12, 10, 9, 59, 59, TimeSpan.Zero);

        var status = AuctionRules.GetStatus(start, end, null, now);

        Assert.Equal("upcoming", status);
    }

    [Fact]
    public void GetStatus_AtExactStartTime_ReturnsActive()
    {
        var start = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);
        var end = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        var status = AuctionRules.GetStatus(start, end, null, start);

        Assert.Equal("active", status);
    }

    [Fact]
    public void GetStatus_BetweenStartAndEndTime_ReturnsActive()
    {
        var start = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);
        var end = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        var now = new DateTimeOffset(2026, 12, 10, 11, 0, 0, TimeSpan.Zero);

        var status = AuctionRules.GetStatus(start, end, null, now);

        Assert.Equal("active", status);
    }

    [Fact]
    public void GetStatus_AtExactEndTime_ReturnsEnded()
    {
        var start = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);
        var end = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        var status = AuctionRules.GetStatus(start, end, null, end);

        Assert.Equal("ended", status);
    }

    [Fact]
    public void GetStatus_AfterEndTime_ReturnsEnded()
    {
        var start = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);
        var end = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        var now = new DateTimeOffset(2026, 12, 10, 12, 0, 1, TimeSpan.Zero);

        var status = AuctionRules.GetStatus(start, end, null, now);

        Assert.Equal("ended", status);
    }

    [Fact]
    public void GetStatus_WhenCancelled_ReturnsCancelledRegardlessOfTime()
    {
        var start = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);
        var end = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        var cancelledAt = new DateTimeOffset(2026, 12, 10, 9, 30, 0, TimeSpan.Zero);
        var now = new DateTimeOffset(2026, 12, 10, 11, 0, 0, TimeSpan.Zero);

        var status = AuctionRules.GetStatus(start, end, cancelledAt, now);

        Assert.Equal("cancelled", status);
    }

}
