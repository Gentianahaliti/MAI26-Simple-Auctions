using SimpleAuctions.Rules;

namespace simple_auctions_main.Tests.Unit;

/// <summary>
/// Rule D2 - unit tests, boundary values:
/// Bids can only be placed while the auction is active (start_time <= now < end_time and not cancelled).
/// Tests BidRules.ValidateAuctionIsActive directly, without HTTP or database.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Rule", "D2")]
public class BidActiveWindowRuleTests
{
    private static readonly DateTimeOffset StartTime = new(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset EndTime = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    // ---------- Valid bids (auction is active) ----------

    [Fact]
    public void Bid_DuringActiveWindow_IsValid()
    {
        var now = new DateTimeOffset(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);

        string? error = BidRules.ValidateAuctionIsActive(StartTime, EndTime, cancelledAt: null, now);

        Assert.Null(error);
    }

    [Fact]
    public void Bid_ExactlyAtStartTime_IsValid()
    {
        // Boundary: start_time <= now is allowed
        string? error = BidRules.ValidateAuctionIsActive(StartTime, EndTime, cancelledAt: null, StartTime);

        Assert.Null(error);
    }

    [Fact]
    public void Bid_OneSecondBeforeEndTime_IsValid()
    {
        var now = EndTime.AddSeconds(-1);

        string? error = BidRules.ValidateAuctionIsActive(StartTime, EndTime, cancelledAt: null, now);

        Assert.Null(error);
    }

    // ---------- Invalid bids (auction is not active) ----------

    [Fact]
    public void Bid_BeforeStartTime_IsInvalid()
    {
        var now = StartTime.AddSeconds(-1);

        string? error = BidRules.ValidateAuctionIsActive(StartTime, EndTime, cancelledAt: null, now);

        Assert.NotNull(error);
    }

    [Fact]
    public void Bid_ExactlyAtEndTime_IsInvalid()
    {
        // Boundary: now < end_time is required, so exact end_time is ended
        string? error = BidRules.ValidateAuctionIsActive(StartTime, EndTime, cancelledAt: null, EndTime);

        Assert.NotNull(error);
    }

    [Fact]
    public void Bid_AfterEndTime_IsInvalid()
    {
        var now = EndTime.AddSeconds(1);

        string? error = BidRules.ValidateAuctionIsActive(StartTime, EndTime, cancelledAt: null, now);

        Assert.NotNull(error);
    }

    [Fact]
    public void Bid_OnCancelledAuction_IsInvalid()
    {
        var now = new DateTimeOffset(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);
        var cancelledAt = new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);

        string? error = BidRules.ValidateAuctionIsActive(StartTime, EndTime, cancelledAt, now);

        Assert.NotNull(error);
    }
}
