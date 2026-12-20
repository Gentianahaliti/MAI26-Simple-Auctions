using SimpleAuctions.Rules;

namespace simple_auctions_main.Tests.Unit;

/// <summary>
/// Rule B6 (sheet "Regler", row 31) - unit tests, equivalence classes and boundary values:
///
///     Year (model year) is required and must be within the allowed range (otherwise 400).
///     Test cases from the sheet: min - 1, min, max, max + 1; text instead of a number; missing
///
/// The allowed range is 1900 up to next year, because new model years are sold the year before.
/// The max depends on today's date, so the rule gets "now" as a parameter.
/// The tests use a fixed date (15 June 2026), so they give the same result every year:
///     min = 1900, max = 2027
///
/// "Text instead of a number" can not be tested here, because the method only accepts numbers.
/// That case is tested through the API in AuctionYearIntegrationTests.
///
/// Tests AuctionRules.ValidateYear directly, without HTTP or database.
/// ValidateYear returns null when the year is valid, otherwise an error message.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Rule", "B6")]
public class AuctionYearRuleTests
{
    // A fixed "now" for all tests: 15 June 2026, 12:00 UTC
    private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    // ---------- Valid years ----------

    [Theory]
    [InlineData(1900)]  // min: the lowest allowed year
    [InlineData(2020)]  // a normal year
    [InlineData(2026)]  // this year
    [InlineData(2027)]  // max: next year
    public void Year_WithinRange_IsValid(int year)
    {
        // Act: ask the rule if the year is valid
        string? error = AuctionRules.ValidateYear(year, Now);

        // Assert: no error message means that the year is valid
        Assert.Null(error);
    }

    // ---------- Missing year ----------

    [Fact]
    public void Year_Missing_IsInvalid()
    {
        // Arrange: null means that the year was not sent at all
        int? year = null;

        // Act
        string? error = AuctionRules.ValidateYear(year, Now);

        // Assert: an error message means that the year is invalid
        Assert.NotNull(error);
    }

    // ---------- Year outside the range ----------

    [Theory]
    [InlineData(1899)]  // min - 1
    [InlineData(2028)]  // max + 1 (the year after next year)
    public void Year_OutsideRange_IsInvalid(int year)
    {
        // Act
        string? error = AuctionRules.ValidateYear(year, Now);

        // Assert
        Assert.NotNull(error);
    }

    // ---------- The max follows the date ----------

    [Fact]
    public void Year_MaxFollowsTheDate_NextYearIsValidAlsoIn2030()
    {
        // Arrange: another "now", 1 January 2030. Then the max is 2031.
        DateTimeOffset now2030 = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);

        // Act
        string? errorFor2031 = AuctionRules.ValidateYear(2031, now2030);
        string? errorFor2032 = AuctionRules.ValidateYear(2032, now2030);

        // Assert: 2031 (next year) is valid, 2032 (max + 1) is not
        Assert.Null(errorFor2031);
        Assert.NotNull(errorFor2032);
    }
}