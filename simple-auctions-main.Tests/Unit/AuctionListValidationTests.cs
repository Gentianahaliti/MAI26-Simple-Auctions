using Microsoft.Extensions.Configuration;
using SimpleAuctions.Repositories;

namespace simple_auctions_main.Tests.Unit;

public class AuctionListValidationTests
{
    private static AuctionRepository CreateRepository() => new(
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:AuctionDatabase"] = "Server=127.0.0.1;Database=unused;"
        }).Build());

    [Fact]
    [Trait("Rule", "E1")]
    public async Task UnknownSortIsRejectedBeforeDatabaseAccess()
    {
        var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => CreateRepository().GetAll("unknown"));
        Assert.Equal("sort", exception.ParamName);
    }

    [Fact]
    [Trait("Rule", "E2")]
    public async Task UnknownStatusIsRejectedBeforeDatabaseAccess()
    {
        var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => CreateRepository().GetAll(status: "unknown"));
        Assert.Equal("status", exception.ParamName);
    }

    [Fact]
    [Trait("Rule", "E2")]
    public async Task UnknownCategoryIsRejectedBeforeDatabaseAccess()
    {
        var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => CreateRepository().GetAll(category: "Motorcycle"));
        Assert.Equal("category", exception.ParamName);
    }
}
