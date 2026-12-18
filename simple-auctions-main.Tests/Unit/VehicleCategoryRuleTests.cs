using SimpleAuctions.Rules;

namespace simple_auctions_main.Tests.Unit;

public class VehicleCategoryRuleTests
{
    [Theory]
    [InlineData("Bilar", "bilar")]
    [InlineData("Yrkesfordon", "yrkesfordon")]
    [InlineData("Sportbil", "sportbilar")]
    [InlineData("Personbil", "personbil")]
    [InlineData(" personbil ", "personbil")]
    public void ValidCategoryMapsToDatabase(string input, string expected)
    {
        Assert.True(VehicleCategoryRules.TryGetDatabaseCategory(input, out var actual));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Motorcykel")]
    [InlineData("Sportbilar")]
    public void MissingOrInvalidCategoryIsRejected(string? input)
    {
        Assert.False(VehicleCategoryRules.TryGetDatabaseCategory(input, out _));
    }
}
