using SimpleAuctions.Rules;

namespace simple_auctions_main.Tests.Unit;

/// <summary>
/// Rule 12 (datasheet "Regler", row 13) - unit test, boundary-values:
///     
///     Name 1-200 characters after trim (or 400 Bad Request).
///     limits: emty (0), whitespace, 1, 200 and 201 characters.
/// 
/// Tests AuctionRules.ValidateName directly, without HTTP nor database.
/// ValidateName returns null when the name is valid, else an error message.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Rule", "12")]
public class AuctionNameRuleTests
{
    // ---------- Valid boundary values ----------

    [Theory]
    [InlineData(1)]   // lower boundary
    [InlineData(2)]   // just above lower boundary
    [InlineData(199)] // just below upper boundary
    [InlineData(200)] // upper boundary
    public void Name_WithAllowedLength_IsValid(int length)
    {
        string name = new('A', length);

        Assert.Null(AuctionRules.ValidateName(name));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    public void Name_WithSurroundingWhitespace_IsTrimmedBeforeLengthCheck(int lengthAfterTrim)
    {
        // 3 and 202 characters before trimming – the length is counted after trimming.
        string name = " " + new string('A', lengthAfterTrim) + " ";

        Assert.Null(AuctionRules.ValidateName(name));
    }

    // ---------- Invalid boundary values ----------

    [Theory]
    [InlineData(null)]     // missing
    [InlineData("")]       // 0 characters
    [InlineData(" ")]      // a single space
    [InlineData("     ")]  // spaces only
    [InlineData("\t\n ")]  // mixed whitespace characters only
    public void Name_EmptyAfterTrimming_IsInvalid(string? name)
    {
        Assert.NotNull(AuctionRules.ValidateName(name));
    }

    [Theory]
    [InlineData(201)] // just above upper boundary
    [InlineData(500)] // far above upper boundary
    public void Name_LongerThan200Characters_IsInvalid(int length)
    {
        string name = new('A', length);

        Assert.NotNull(AuctionRules.ValidateName(name));
    }

    [Fact]
    public void Name_With201CharactersAfterTrimming_IsInvalid()
    {
        string name = "  " + new string('A', 201) + "  ";

        Assert.NotNull(AuctionRules.ValidateName(name));
    }
}