using SimpleAuctions.Rules;
using Xunit;

// Enhetsnivå (TDD, commit 3): rena regler för auktionsfönstret,
// startpris, admin-avbrytning och statusavledning. Alla gränsvärden
// är valda utifrav schemat (script.sql) och seedens statusmatris:
//   cancelled_at IS NOT NULL -> cancelled
//   now <  start_time        -> upcoming
//   now >= end_time          -> ended
//   annars                   -> active

public class AuctionRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Start = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset End = new(2026, 12, 4, 14, 0, 0, TimeSpan.Zero);

    #region ValidateWindow (skapa auktion)

    [Fact]
    public void ValidateWindow_AcceptsFutureWindow()
    {
        Assert.Null(AuctionRules.ValidateWindow(Now, Now.AddHours(1), Now.AddHours(2)));
    }

    [Fact]
    public void ValidateWindow_AcceptsWindowStartingNow()
    {
        // Gränsvärde: start exakt vid nu är okej (auktionen öppnas direkt).
        Assert.Null(AuctionRules.ValidateWindow(Now, Now, Now.AddHours(1)));
    }

    [Fact]
    public void ValidateWindow_RejectsWindowInThePast()
    {
        var message = AuctionRules.ValidateWindow(Now, Now.AddHours(-1), Now.AddHours(1));
        Assert.StartsWith("Starttiden måste vara i framtiden", message);
    }

    [Fact]
    public void ValidateWindow_RejectsWindowWithoutDuration()
    {
        // Gränsvärde: end == start (noll längd) bryter schemats
        // ck_auctions_window (end_time > start_time).
        Assert.StartsWith("Sluttiden måste vara efter starttiden", AuctionRules.ValidateWindow(Now, Start, Start));
    }

    [Fact]
    public void ValidateWindow_RejectsInvertedWindow()
    {
        Assert.StartsWith("Sluttiden måste vara efter starttiden", AuctionRules.ValidateWindow(Now, End, Start));
    }

    #endregion

    #region ValidateStartPrice (startpris vs kategori-minimum)

    [Fact]
    public void ValidateStartPrice_AcceptsPriceAtCategoryMinimum()
    {
        // Gränsvärde: exakt minimipriset för kategorin godkänns.
        Assert.Null(AuctionRules.ValidateStartPrice(10000.00m, 10000.00m));
    }

    [Fact]
    public void ValidateStartPrice_RejectsZeroPriceBelowCategoryMinimum()
    {
        // Schemat backstoppar bara start_price >= 0; regelbrott mot
        // kategoriminimumet (även 0) avslås av applikationen.
        Assert.StartsWith("Startpriset måste vara minst", AuctionRules.ValidateStartPrice(0.00m, 10000.00m));
    }

    [Fact]
    public void ValidateStartPrice_RejectsPriceBelowCategoryMinimum()
    {
        var message = AuctionRules.ValidateStartPrice(9999.99m, 10000.00m);
        Assert.StartsWith("Startpriset måste vara minst", message);
    }

    [Fact]
    public void ValidateStartPrice_RejectsMoreThanTwoDecimals()
    {
        var message = AuctionRules.ValidateStartPrice(10000.125m, 10000.00m);
        Assert.StartsWith("Startpriset får ha högst två decimaler", message);
    }

    [Fact]
    public void ValidateStartPrice_RejectsNegativePrice()
    {
        var message = AuctionRules.ValidateStartPrice(-1.00m, 0.00m);
        Assert.StartsWith("Startpriset kan inte vara negativt", message);
    }

    #endregion

    #region CanCancel (admin)

    [Fact]
    public void CanCancel_AllowsActiveAuction()
    {
        // Endast pågående auktioner kan avbrytas (A3).
        Assert.True(AuctionRules.CanCancel(Now, Start, End, cancelled: false));
    }

    [Fact]
    public void CanCancel_AllowsActiveAuctionExactlyAtStart()
    {
        Assert.True(AuctionRules.CanCancel(Start, Start, End, cancelled: false));
    }

    [Fact]
    public void CanCancel_RejectsUpcomingAuction()
    {
        Assert.False(AuctionRules.CanCancel(Start.AddSeconds(-1), Start, End, cancelled: false));
    }

    [Fact]
    public void CanCancel_RejectsEndedAuctionExactlyAtEnd()
    {
        // Gränsvärde: exakt vid sluttiden är auktionen avslutad –
        // avbrytning gäller inte längre (A3).
        Assert.False(AuctionRules.CanCancel(End, Start, End, cancelled: false));
    }

    [Fact]
    public void CanCancel_RejectsAlreadyCancelledAuction()
    {
        Assert.False(AuctionRules.CanCancel(Now, Start, End, cancelled: true));
    }

    #endregion

    #region Status (avledning)

    [Fact]
    public void Status_IsCancelledWhenCancelled()
    {
        Assert.Equal("cancelled", AuctionRules.Status(Now, Start, End, cancelled: true));
    }

    [Fact]
    public void Status_CancelledTakesPrecedenceOverEnded()
    {
        // Ordningen i schemat: cancelled kontrolleras först.
        Assert.Equal("cancelled", AuctionRules.Status(End.AddDays(1), Start, End, cancelled: true));
    }

    [Fact]
    public void Status_IsUpcomingBeforeStart()
    {
        Assert.Equal("upcoming", AuctionRules.Status(Start.AddSeconds(-1), Start, End, cancelled: false));
    }

    [Fact]
    public void Status_IsActiveExactlyAtStart()
    {
        // Gränsvärde: upcoming gäller endast när now < start_time.
        Assert.Equal("active", AuctionRules.Status(Start, Start, End, cancelled: false));
    }

    [Fact]
    public void Status_IsEndedExactlyAtEnd()
    {
        // Gränsvärde: ended gäller när now >= end_time.
        Assert.Equal("ended", AuctionRules.Status(End, Start, End, cancelled: false));
    }

    [Fact]
    public void Status_IsActiveInsideWindow()
    {
        Assert.Equal("active", AuctionRules.Status(Now, Start, End, cancelled: false));
    }

    #endregion
}
