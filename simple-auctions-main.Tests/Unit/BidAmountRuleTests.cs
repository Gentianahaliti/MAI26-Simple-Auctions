using System.Globalization;
using SimpleAuctions.Rules;

namespace simple_auctions_main.Tests.Unit;

/// <summary>
/// Rule D1 (sheet "Regler", row 36) and rule 22 - unit tests, boundary values:
///
///     D1: the bid amount must be greater than zero (otherwise 400).
///         Test cases from the sheet: negative amount; zero; the smallest
///         positive amount (0,01).
///     22: the amount may have at most two decimal places.
///
/// Tests BidRules.Validate directly, without HTTP or database.
/// Validate returns null when the amount is valid, otherwise an error message.
///
/// Note: C# does not allow decimal values in [InlineData], so the amounts are written
/// as text and converted with decimal.Parse. InvariantCulture means that "." is the decimal separator.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Rule", "D1")]
public class BidAmountRuleTests
{
    // ---------- Valid amounts ----------

    [Theory]
    [InlineData("0.01")]   // the smallest positive amount (the boundary)
    [InlineData("1")]      // a whole amount
    [InlineData("10000.50")] // two decimal places (the boundary for rule 22)
    [InlineData("12500.5")]  // fewer than two decimal places
    public void Amount_PositiveWithAtMostTwoDecimals_IsValid(string amountText)
    {
        // Arrange: convert the text to a decimal
        decimal amount = decimal.Parse(amountText, CultureInfo.InvariantCulture);

        // Act: ask the rule if the amount is valid
        string? error = BidRules.Validate(amount);

        // Assert: no error message means that the amount is valid
        Assert.Null(error);
    }

    // ---------- Invalid amounts: zero or negative (D1) ----------

    [Theory]
    [InlineData("0")]      // zero (the boundary)
    [InlineData("-0.01")]  // just below zero (the boundary - 0,01)
    [InlineData("-100")]   // clearly negative
    public void Amount_ZeroOrNegative_IsInvalid(string amountText)
    {
        // Arrange
        decimal amount = decimal.Parse(amountText, CultureInfo.InvariantCulture);

        // Act
        string? error = BidRules.Validate(amount);

        // Assert: an error message means that the amount is invalid
        Assert.NotNull(error);
    }

    // ---------- Invalid amounts: too many decimal places (rule 22) ----------

    [Theory]
    [InlineData("100.001")] // three decimal places (just above the boundary)
    [InlineData("0.001")]   // three decimal places on the smallest positive amount
    public void Amount_MoreThanTwoDecimals_IsInvalid(string amountText)
    {
        // Arrange
        decimal amount = decimal.Parse(amountText, CultureInfo.InvariantCulture);

        // Act
        string? error = BidRules.Validate(amount);

        // Assert
        Assert.NotNull(error);
    }
}