using SimpleAuctions.DTOs;
using SimpleAuctions.Models;
using SimpleAuctions.Repositories;
using SimpleAuctions.Rules;

namespace SimpleAuctions.Endpoints;

public static class BidEndpoints
{
    public static void MapBidEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/auctions/{id:int}/bids");
        group.MapGet("", async (int id, AuctionRepository auctions, BidRepository bids) =>
        {
            if (await auctions.GetById(id) is null) return Results.NotFound();
            return Results.Ok(await bids.GetByAuction(id));
        });
        group.MapPost("", async (int id, CreateBidDto data, HttpContext context, AuctionRepository auctions, BidRepository repository) =>
        {
            int? buyerId = context.Session.GetInt32("UserId");
            if (buyerId is null) return Results.Unauthorized();

            // Rule D3: get the auction, so that we know who the seller is
            Auction? auction = await auctions.GetById(id);
            if (auction is null)
                return Results.NotFound();

            // Rule D3: the seller is not allowed to bid on their own auction (403 Forbidden)
            string? sellerError = BidRules.ValidateBidderIsNotSeller(buyerId.Value, auction.SellerId);
            if (sellerError is not null)
                return Results.Json(new { message = sellerError }, statusCode: StatusCodes.Status403Forbidden);

            var result = await repository.Create(id, data.Amount, buyerId.Value);
            if (!result.Found) return Results.NotFound();
            if (result.Error is not null) return Results.BadRequest(new { message = result.Error });
            return Results.Created($"/api/auctions/{id}/bids", result.Bid);
        });
    }
}
