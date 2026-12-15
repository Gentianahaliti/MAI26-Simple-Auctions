using SimpleAuctions.Rules;

namespace simple_auctions_main.Tests.Unit;

/// <summary>
/// Rule B5 (sheet "Regler", row 30) - unit tests, equivalence classes and boundary values:
///
///     Model is required (otherwise 400).
///     Test cases from the sheet: missing; empty; max length and max length + 1
///
/// The max length is 100 characters, because the column vehicles.model is VARCHAR(100).
/// Like the name (rule 12) and the description (rule B1), the model is trimmed first,
/// so only spaces counts as empty.
///
/// Tests AuctionRules.ValidateModel directly, without HTTP or database.
/// ValidateModel returns null when the model is valid, otherwise an error message.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Rule", "B5")]
public class AuctionModelRuleTests
{
    // ---------- Valid models ----------

    [Theory]
    [InlineData(1)]    // lower boundary: the shortest allowed model
    [InlineData(10)]   // a normal model name
    [InlineData(100)]  // upper boundary: exactly the max length
    public void Model_WithinMaxLength_IsValid(int length)
    {
        // Arrange: create a text with exactly "length" characters, e.g. "aaa" for length 3
        string model = new string('a', length);

        // Act: ask the rule if the model is valid
        string? error = AuctionRules.ValidateModel(model);

        // Assert: no error message means that the model is valid
        Assert.Null(error);
    }
    
    [Fact]
    public void Model_MaxLengthWithSpacesAround_IsValid()
    {
        // Arrange: 100 characters, plus spaces before and after.
        // The spaces are removed by Trim, so the length that counts is 100.
        string model = "  " + new string('a', 100) + "  ";

        // Act
        string? error = AuctionRules.ValidateModel(model);

        // Assert
        Assert.Null(error);
    }

    // ---------- Missing or empty model ----------

    [Fact]
    public void Model_Missing_IsInvalid()
    {
        // Arrange: null means that the model was not sent at all
        string? model = null;

        // Act
        string? error = AuctionRules.ValidateModel(model);

        // Assert: an error message means that the model is invalid
        Assert.NotNull(error);
    }

    [Theory]
    [InlineData("")]     // empty text
    [InlineData("   ")]  // only spaces, empty after Trim
    public void Model_Empty_IsInvalid(string model)
    {
        // Act
        string? error = AuctionRules.ValidateModel(model);

        // Assert
        Assert.NotNull(error);
    }

    // ---------- Too long model ----------

    [Fact]
    public void Model_MaxLengthPlusOne_IsInvalid()
    {
        // Arrange: 101 characters, one more than allowed
        string model = new string('a', 101);

        // Act
        string? error = AuctionRules.ValidateModel(model);

        // Assert
        Assert.NotNull(error);
    }
}