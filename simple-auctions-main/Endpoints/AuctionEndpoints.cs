using SimpleAuctions.DTOs;
using SimpleAuctions.Repositories;
using SimpleAuctions.Rules;

namespace SimpleAuctions.Endpoints;

public static class AuctionEndpoints
{
    public static void MapAuctionEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/auctions");
        group.MapGet("", async (string? status, string? sort, AuctionRepository repository) =>
        {
            try
            {
                return Results.Ok(await repository.GetAll(sort ?? "newest", status));
            }
            catch (ArgumentOutOfRangeException exception)
            {
                string message = exception.ParamName == "status"
                    ? "Unknown status option."
                    : "Unknown sort option.";
                return Results.BadRequest(new { message });
            }
        });
        group.MapGet("/mine", async (HttpContext context, AuctionRepository repository) =>
        {
            int? sellerId = context.Session.GetInt32("UserId");
            if (sellerId is null) return Results.Unauthorized();
            return Results.Ok(await repository.GetBySeller(sellerId.Value));
        });
        group.MapGet("/my-bids", async (HttpContext context, AuctionRepository repository) =>
        {
            int? bidderId = context.Session.GetInt32("UserId");
            if (bidderId is null) return Results.Unauthorized();
            return Results.Ok(await repository.GetByBidder(bidderId.Value));
        });
        group.MapGet("/{id:int}", async (int id, AuctionRepository auctions, BidRepository bids) =>
        {
            var auction = await auctions.GetById(id);
            if (auction is null) return Results.NotFound();
            var history = await bids.GetByAuction(id);
            bool ended = DateTimeOffset.UtcNow >= auction.EndTime;
            var highest = BidRules.HighestBid(history);
            return Results.Ok(new
            {
                auction.Id, auction.Name, auction.EndTime, auction.SellerId,
                ended, currentPrice = highest?.Amount,
                winnerId = ended ? highest?.BuyerId : null,
                bids = history
            });
        });
        group.MapPost("", async (CreateAuctionDto data, HttpContext context, AuctionRepository repository) =>
        {
            int? sellerId = context.Session.GetInt32("UserId");
            if (sellerId is null) return Results.Unauthorized();
            DateTimeOffset now = DateTimeOffset.UtcNow;
            bool endTimeIsInFuture = AuctionRules.IsEndTimeInFuture(data.EndTime, now);
            if (AuctionRules.ValidateName(data.Name) is not null
                || !endTimeIsInFuture)
                return Results.BadRequest(new { message = "Name (1–200 characters) and a future endTime are required." });
            var auction = await repository.Create(data.Name.Trim(), data.EndTime, sellerId.Value);
            return Results.Created($"/api/auctions/{auction.Id}", auction);
        });
    }
}
