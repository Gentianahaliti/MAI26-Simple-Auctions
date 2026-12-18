using SimpleAuctions.Rules;

namespace simple_auctions_main.Tests.Unit;

/// <summary>
/// Rule D3 (sheet "Regler") - unit tests:
///
///     The seller is not allowed to bid on their own auction.
///     Test cases from the sheet: the seller bids -> rejected; another user -> 201
///
/// Tests BidRules.ValidateBidderIsNotSeller directly, without HTTP or database.
/// ValidateBidderIsNotSeller returns null when the bid is allowed, otherwise an error message.
/// </summary>
[Trait("Category", "Unit")]
[Trait("Rule", "D3")]
public class BidSellerRuleTests
{
    // ---------- Another user bids ----------

    [Theory]
    [InlineData(2, 1)]    // the buyer has a higher id than the seller
    [InlineData(1, 2)]    // the buyer has a lower id than the seller
    [InlineData(11, 10)]  // the ids are close to each other
    public void AnotherUser_IsAllowedToBid(int bidderId, int sellerId)
    {
        // Act: ask the rule if this user may bid
        string? error = BidRules.ValidateBidderIsNotSeller(bidderId, sellerId);

        // Assert: no error message means that the bid is allowed
        Assert.Null(error);
    }

    // ---------- The seller bids ----------

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    public void Seller_IsNotAllowedToBid(int userId)
    {
        // Arrange: the same user is both the seller and the bidder
        int sellerId = userId;
        int bidderId = userId;

        // Act: ask the rule if this user may bid
        string? error = BidRules.ValidateBidderIsNotSeller(bidderId, sellerId);

        // Assert: there is an error message, so the bid is rejected
        Assert.NotNull(error);
    }
}