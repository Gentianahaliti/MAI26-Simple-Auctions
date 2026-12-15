using System.Globalization;
using SimpleAuctions.Rules;

namespace simple_auctions_main.Tests.Unit;

/// <summary>
/// Rule D4 (sheet "Regler", row 39) - unit tests, boundary values:
///
///     The first bid must be at least the start price (otherwise 400).
///     Test cases from the sheet: start price - 0,01; exactly the start price; start price + 0,01
///
/// Tests BidRules.ValidateFirstBid directly, without HTTP or database.
/// ValidateFirstBid returns null when the bid is valid, otherwise an error message.
///
/// Note: C# does not allow decimal values in [InlineData], so the amounts are written
/// as text and converted with decimal.Parse. InvariantCulture means that "." is the decimal separator.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Rule", "D4")]
public class BidFirstBidRuleTests
{
    // ---------- Valid first bids ----------

    [Theory]
    [InlineData("10000", "10000")]     // exactly the start price (the boundary)
    [InlineData("10000", "10000.01")]  // start price + 0,01
    [InlineData("10000", "50000")]     // much more than the start price
    [InlineData("0.01", "0.01")]       // the lowest possible start price (rule B2), exactly
    public void FirstBid_AtLeastStartPrice_IsValid(string startPriceText, string amountText)
    {
        // Arrange: convert the texts to decimals
        decimal startPrice = decimal.Parse(startPriceText, CultureInfo.InvariantCulture);
        decimal amount = decimal.Parse(amountText, CultureInfo.InvariantCulture);

        // Act: ask the rule if the first bid is valid
        string? error = BidRules.ValidateFirstBid(amount, startPrice);

        // Assert: no error message means that the bid is valid
        Assert.Null(error);
    }

    // ---------- Invalid first bids ----------

    [Theory]
    [InlineData("10000", "9999.99")]  // start price - 0,01 (just below the boundary)
    [InlineData("10000", "5000")]     // much less than the start price
    [InlineData("10000", "0")]        // zero
    public void FirstBid_LessThanStartPrice_IsInvalid(string startPriceText, string amountText)
    {
        // Arrange
        decimal startPrice = decimal.Parse(startPriceText, CultureInfo.InvariantCulture);
        decimal amount = decimal.Parse(amountText, CultureInfo.InvariantCulture);

        // Act
        string? error = BidRules.ValidateFirstBid(amount, startPrice);

        // Assert: an error message means that the bid is invalid
        Assert.NotNull(error);
    }
}
