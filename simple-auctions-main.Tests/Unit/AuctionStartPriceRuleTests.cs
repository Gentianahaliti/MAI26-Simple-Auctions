using System.Globalization;
using SimpleAuctions.Rules;

namespace simple_auctions_main.Tests.Unit;

/// <summary>
/// Rule B2 (sheet "Regler", row 27) - unit tests, equivalence classes and boundary values:
///
///     Start price is required, greater than 0, and has at most two decimals (otherwise 400).
///     Test cases from the sheet: 0; 0,01; -1; 10,555
///
/// Tests AuctionRules.ValidateStartPrice directly, without HTTP or database.
/// ValidateStartPrice returns null when the start price is valid, otherwise an error message.
///
/// Note: C# does not allow decimal values in [InlineData], so the prices are written
/// as text and converted with decimal.Parse. InvariantCulture means that "." is the decimal separator.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Rule", "B2")]
public class AuctionStartPriceRuleTests
{
    // ---------- Valid start prices ----------

    [Theory]
    [InlineData("0.01")]   // lower boundary: the smallest allowed price
    [InlineData("1")]      // whole number
    [InlineData("10.5")]   // one decimal
    [InlineData("10.55")]  // two decimals (upper boundary for decimals)
    [InlineData("25000")]  // a normal price for a vehicle
    public void StartPrice_GreaterThanZeroWithAtMostTwoDecimals_IsValid(string text)
    {
        // Arrange: convert the text to a decimal
        decimal startPrice = decimal.Parse(text, CultureInfo.InvariantCulture);

        // Act: ask the rule if the start price is valid
        string? error = AuctionRules.ValidateStartPrice(startPrice);

        // Assert: no error message means that the price is valid
        Assert.Null(error);
    }

    // ---------- Missing start price ----------

    [Fact]
    public void StartPrice_Missing_IsInvalid()
    {
        // Arrange: no start price was sent
        decimal? startPrice = null;

        // Act: ask the rule if the start price is valid
        string? error = AuctionRules.ValidateStartPrice(startPrice);

        // Assert: there should be an error message
        Assert.NotNull(error);
    }

    // ---------- Start price is 0 or less ----------

    [Theory]
    [InlineData("0")]      // boundary: 0 is not greater than 0
    [InlineData("-0.01")]  // just below 0
    [InlineData("-1")]     // negative whole number
    public void StartPrice_ZeroOrNegative_IsInvalid(string text)
    {
        // Arrange: convert the text to a decimal
        decimal startPrice = decimal.Parse(text, CultureInfo.InvariantCulture);

        // Act: ask the rule if the start price is valid
        string? error = AuctionRules.ValidateStartPrice(startPrice);

        // Assert: there should be an error message
        Assert.NotNull(error);
    }

    // ---------- Start price with too many decimals ----------

    [Theory]
    [InlineData("10.555")] // three decimals
    [InlineData("0.001")]  // three decimals, and smaller than 0.01
    public void StartPrice_MoreThanTwoDecimals_IsInvalid(string text)
    {
        // Arrange: convert the text to a decimal
        decimal startPrice = decimal.Parse(text, CultureInfo.InvariantCulture);

        // Act: ask the rule if the start price is valid
        string? error = AuctionRules.ValidateStartPrice(startPrice);

        // Assert: there should be an error message
        Assert.NotNull(error);
    }
}
