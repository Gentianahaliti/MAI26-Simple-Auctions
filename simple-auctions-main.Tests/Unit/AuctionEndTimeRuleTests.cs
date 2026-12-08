using SimpleAuctions.Rules;

namespace simple_auctions_main.Tests.Unit;

/// <summary>
/// Rule 13 (sheet "Regler", row 13) - unit tests, boundary values:
///     1 year before now               -> not in the future
///     1 hour before now               -> not in the future
///     1 second before now             -> not in the future
///     100 ns before now               -> not in the future (the smallest unit that DateTimeOffset can store)
///     exactly now                     .> not in the future
///     100 ns after now                -> in the future (the smallest unit that DateTimeOffset can store)
///     1 second after now              -> in the future
///     1 hour after now                -> in the future
///     1 year after now                -> in the future
///     exactly now (but timezone +2h)  -> not in the future
///     now + 1s (timezone +2h)         -> in the future
///     
///     note 1:     the reference/inparameter "now" is defined in the tests, 
///                 which makes the tests independent from what time they are run
///     note 2:     the reference/inparameter "_timeNow" ensures that hours of the day
///                 doesnt matter
/// </summary>  

[Trait("Category", "Unit")]
[Trait("Rule", "13")]
public class AuctionEndTimeRuleTests
{
    // "_now" is fixed to 1 Jan 2030, 12:00:00 UTC, private = only for this test, readonly = cannot be changed after creation
    private readonly DateTimeOffset _now = new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);

    // "_testNow" is fixed to 1 Jan 2030, 12:00:00 UTC + 2h. +2h is to check that the test is not dependent on the time of the day
    private readonly DateTimeOffset _testNow = new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.FromHours(2));

    [Fact]
    public void EndTime_OneYearBeforeNow_IsNotInFuture()
    {
        // ArrayRange: set end time to 1 year before now
        DateTimeOffset endTime = _now.AddYears(-1);

        // Act: ask the rule if end time is in the future
        bool result = AuctionRules.IsEndTimeInFuture(endTime, _now);

        // Assert: that end Time should not be in the future
        Assert.False(result);
    }

    [Fact]
    public void EndTime_OneHourBeforeNow_IsNotInFuture()
    {
        // Arrange: end tiem 1h before now
        DateTimeOffset endTime = _now.AddHours(-1);

        // Act: ask rule if end time is in the future
        bool result = AuctionRules.IsEndTimeInFuture(endTime, _now);

        // Assert: should not be in the future
        Assert.False(result);
    }

    [Fact]
    public void EndTime_OneSecondBeforeNow_IsNotInFuture()
    {
        // Arrange: end time 1s before now
        DateTimeOffset endTime = _now.AddSeconds(-1);

        // Act: ask the rule if end time is in the future
        bool result = AuctionRules.IsEndTimeInFuture(endTime, _now);

        // Assert: it shouldn't be in the future
        Assert.False(result);
    }

    [Fact]
    public void EndTime_OneHundredNanoSecondBeforeNow_IsNotInFuture()
    {
        // Arrange: set end time to 100 nano seconds before now
        DateTimeOffset endTime = _now.AddTicks(-1);

        // Act: ask the rule if endtime is in the future
        bool result = AuctionRules.IsEndTimeInFuture(endTime, _now);

        // Assert: that it should not be in the future
        Assert.False(result);
    }

    [Fact]
    public void EndTime_ExactlyNow_IsNotInFuture()
    {
        // Arrange: set end time to exactly now
        DateTimeOffset endTime = _now;

        // Act: ask the rule if end time exactly now is in the future
        bool result = AuctionRules.IsEndTimeInFuture(endTime, _now);

        // Assert: it should not be in the future
        Assert.False(result);
    }

    [Fact]
    public void EndTime_OneHundredNanoSecondsAfterNow_IsInFuture()
    {
        // Arrannge: set end time to 100 nano seconds after now
        DateTimeOffset endTime = _now.AddTicks(1);

        // Act: ask the rule if end time is in the future
        bool result = AuctionRules.IsEndTimeInFuture(endTime, _now);

        // Assert: that end time shluld be in the future
        Assert.True(result);
    }

    [Fact]
    public void EndTime_OneSecondAfterNow_IsInFuture()
    {
        // Arrange: set end time 1 second after now
        DateTimeOffset endTime = _now.AddSeconds(1);

        // Act: ask the rule if end time is in the future
        bool result = AuctionRules.IsEndTimeInFuture(endTime, _now);

        // Assert: that end time should be in future
        Assert.True(result);
    }

    [Fact]
    public void EndTime_OneHourAfterNow_IsInFuture()
    {
        // Arrange: set end time to 1h after now
        DateTimeOffset endTime = _now.AddHours(1);

        // Act: ask if the end time is in the future
        bool result = AuctionRules.IsEndTimeInFuture(endTime, _now);

        // Assert: that end time should be in the future
        Assert.True(result);
    }

    [Fact]
    public void EndTime_OneYearAfterNow_IsInFuture()
    {
        // Arrange: set end time to 1 year after now
        DateTimeOffset endTime = _now.AddYears(1);

        // Act: ask the rule if end time is in the future
        bool result = AuctionRules.IsEndTimeInFuture(endTime, _now);

        // Assert: that end time should be in the future
        Assert.True(result);
    }

    // TEsts for UTC + 2h
    [Fact]
    public void EndTime_ExactlyNowUtcTimePlusTwoHours_IsNotInFuture()
    {
        // Arrange: set the end time to exactly now
        DateTimeOffset endTime = _testNow;

        // Act: ask the rule if end time is in the future
        bool result = AuctionRules.IsEndTimeInFuture(endTime, _testNow);

        // Assert: that end time should not be in the future
        Assert.False(result);
    }

    [Fact]
    public void EndTime_OneSecondUtcTimePlusTwoHours_IsInFuture()
    {
        // Arrange: set end time to UTC(2h) + 1s
        DateTimeOffset endTime = _testNow.AddSeconds(1);

        // Act: ask the rule if end time is in the future
        bool result = AuctionRules.IsEndTimeInFuture(endTime, _testNow);

        // Assert: that end time should be in the future
        Assert.True(result);
    }
}