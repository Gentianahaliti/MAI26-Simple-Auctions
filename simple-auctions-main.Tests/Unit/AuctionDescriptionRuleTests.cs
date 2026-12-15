using SimpleAuctions.Rules;

namespace simple_auctions_main.Tests.Unit;

/// <summary>
/// Rule B1 (sheet "Regler", row 26) - unit tests, equivalence classes and boundary values:
///
///     Description is required (otherwise 400).
///     Test cases from the sheet: missing; empty; max length and max length + 1
///
/// The max length is 2000 characters, because the column vehicles.description is VARCHAR(2000).
/// Like the name (rule 12), the description is trimmed first, so only spaces counts as empty.
///
/// Tests AuctionRules.ValidateDescription directly, without HTTP or database.
/// ValidateDescription returns null when the description is valid, otherwise an error message.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Rule", "B1")]
public class AuctionDescriptionRuleTests
{
    // ---------- Valid descriptions ----------

    [Theory]
    [InlineData(1)]     // lower boundary: the shortest allowed description
    [InlineData(50)]    // a normal description
    [InlineData(2000)]  // upper boundary: exactly the max length
    public void Description_WithinMaxLength_IsValid(int length)
    {
        // Arrange: create a text with exactly "length" characters, e.g. "aaa" for length 3
        string description = new string('a', length);

        // Act: ask the rule if the description is valid
        string? error = AuctionRules.ValidateDescription(description);

        // Assert: no error message means that the description is valid
        Assert.Null(error);
    }

    [Fact]
    public void Description_MaxLengthWithSpacesAround_IsValid()
    {
        // Arrange: 2000 characters, plus spaces before and after.
        // The spaces are removed by Trim, so the length that counts is 2000.
        string description = "  " + new string('a', 2000) + "  ";

        // Act
        string? error = AuctionRules.ValidateDescription(description);

        // Assert
        Assert.Null(error);
    }

    // ---------- Missing or empty description ----------

    [Fact]
    public void Description_Missing_IsInvalid()
    {
        // Arrange: null means that the description was not sent at all
        string? description = null;

        // Act
        string? error = AuctionRules.ValidateDescription(description);

        // Assert: an error message means that the description is invalid
        Assert.NotNull(error);
    }

    [Theory]
    [InlineData("")]     // empty text
    [InlineData("   ")]  // only spaces, empty after Trim
    public void Description_Empty_IsInvalid(string description)
    {
        // Act
        string? error = AuctionRules.ValidateDescription(description);

        // Assert
        Assert.NotNull(error);
    }
    
    // ---------- Too long description ----------

    [Fact]
    public void Description_MaxLengthPlusOne_IsInvalid()
    {
        // Arrange: 2001 characters, one more than allowed
        string description = new string('a', 2001);

        // Act
        string? error = AuctionRules.ValidateDescription(description);

        // Assert
        Assert.NotNull(error);
    }
}