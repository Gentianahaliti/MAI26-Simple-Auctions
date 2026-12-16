using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Configuration;
using SimpleAuctions.Endpoints;
using SimpleAuctions.Models;
using SimpleAuctions.Repositories;

namespace simple_auctions_main.Tests.Unit;

public class PersonalAuctionEndpointTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PersonalListRequiresSession(bool bids)
    {
        var context = new DefaultHttpContext { Session = new TestSession() };
        var repository = new FakeAuctionRepository();

        var result = bids
            ? await AuctionEndpoints.GetMyBids(context, repository)
            : await AuctionEndpoints.GetMine(context, repository);

        Assert.IsType<UnauthorizedHttpResult>(result);
        Assert.Null(repository.RequestedSeller);
        Assert.Null(repository.RequestedBidder);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PersonalListUsesSessionUserRatherThanQueryString(bool bids)
    {
        var context = new DefaultHttpContext { Session = new TestSession() };
        context.Session.SetInt32("UserId", 42);
        context.Request.QueryString = new QueryString("?userId=99");
        var repository = new FakeAuctionRepository();

        var result = bids
            ? await AuctionEndpoints.GetMyBids(context, repository)
            : await AuctionEndpoints.GetMine(context, repository);

        Assert.IsType<Ok<List<Auction>>>(result);
        Assert.Equal(bids ? null : 42, repository.RequestedSeller);
        Assert.Equal(bids ? 42 : null, repository.RequestedBidder);
    }

    private sealed class FakeAuctionRepository() : AuctionRepository(
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:AuctionDatabase"] = "Server=127.0.0.1;Database=unused;"
        }).Build())
    {
        public int? RequestedSeller { get; private set; }
        public int? RequestedBidder { get; private set; }

        public override Task<List<Auction>> GetBySeller(int sellerId)
        {
            RequestedSeller = sellerId;
            return Task.FromResult(new List<Auction>());
        }

        public override Task<List<Auction>> GetByBidder(int bidderId)
        {
            RequestedBidder = bidderId;
            return Task.FromResult(new List<Auction>());
        }
    }

    private sealed class TestSession : ISession
    {
        private readonly Dictionary<string, byte[]> values = [];
        public bool IsAvailable => true;
        public string Id => "test-session";
        public IEnumerable<string> Keys => values.Keys;
        public void Clear() => values.Clear();
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Remove(string key) => values.Remove(key);
        public void Set(string key, byte[] value) => values[key] = value;
        public bool TryGetValue(string key, out byte[] value) => values.TryGetValue(key, out value!);
    }
}
