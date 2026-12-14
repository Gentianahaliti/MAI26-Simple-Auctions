using SimpleAuctions.Rules;

namespace simple_auctions_main.Tests.Unit;

// F2: Bara auktioner som inte redan är avslutade eller avbrutna kan avbrytas.
public class AuctionCancelRuleTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ActiveAuction_CanBeCancelled() =>
        Assert.True(AuctionRules.CanBeCancelled(Now.AddHours(1), null, Now));

    [Fact]
    public void UpcomingAuction_CanBeCancelled() =>
        Assert.True(AuctionRules.CanBeCancelled(Now.AddDays(3), null, Now));

    [Fact]
    public void OneSecondBeforeEnd_CanBeCancelled() =>
        Assert.True(AuctionRules.CanBeCancelled(Now.AddSeconds(1), null, Now));

    [Fact]
    public void ExactlyAtEndTime_IsEnded_CannotBeCancelled() =>
        Assert.False(AuctionRules.CanBeCancelled(Now, null, Now));

    [Fact]
    public void OneSecondAfterEnd_CannotBeCancelled() =>
        Assert.False(AuctionRules.CanBeCancelled(Now.AddSeconds(-1), null, Now));

    [Fact]
    public void AlreadyCancelledAuction_CannotBeCancelledAgain() =>
        Assert.False(AuctionRules.CanBeCancelled(Now.AddHours(1), Now.AddMinutes(-5), Now));

    [Fact]
    public void CancelledAndEndedAuction_CannotBeCancelled() =>
        Assert.False(AuctionRules.CanBeCancelled(Now.AddHours(-2), Now.AddHours(-3), Now));
}
