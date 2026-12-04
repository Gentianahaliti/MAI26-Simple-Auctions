using SimpleAuctions.DTOs;
using SimpleAuctions.Repositories;

namespace SimpleAuctions.Endpoints;

public static class AuctionEndpoints
{
    public static void MapAuctionEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/auctions");
        group.MapGet("", async (AuctionRepository repository) => Results.Ok(await repository.GetAll()));
        group.MapGet("/{id:int}", async (int id, AuctionRepository auctions, BidRepository bids) =>
        {
            var auction = await auctions.GetById(id);
            if (auction is null) return Results.NotFound();
            var history = await bids.GetByAuction(id);
            bool ended = DateTimeOffset.UtcNow >= auction.EndTime;
            bool cancelled = auction.CancelledAt is not null;
            var highest = history.FirstOrDefault();
            // Regler: "Avslutad auktion utan bud är osåld, och med bud
            // såld. Avbruten auktion har ingen vinnare." sold härleds
            // här och lagras inte som egen kolumn: en auktion är såld
            // endast om den är avslutad, inte avbruten och har minst
            // ett bud. Vinnaren (högsta bud) visas endast för en såld
            // auktion.
            bool sold = ended && !cancelled && highest is not null;
            return Results.Ok(new
            {
                auction.Id, auction.Name, auction.EndTime, auction.SellerId,
                ended, cancelled, cancelledAt = auction.CancelledAt, sold,
                currentPrice = highest?.Amount,
                winnerId = sold ? highest?.BuyerId : null,
                bids = history
            });
        });
        group.MapPost("", async (CreateAuctionDto data, HttpContext context, AuctionRepository repository) =>
        {
            int? sellerId = context.Session.GetInt32("UserId");
            if (sellerId is null) return Results.Unauthorized();
            if (string.IsNullOrWhiteSpace(data.Name) || data.Name.Trim().Length > 200
                || data.EndTime <= DateTimeOffset.UtcNow || data.EndTime.Year < 1000)
                return Results.BadRequest(new { message = "Name (1–200 characters) and a future endTime are required." });
            var auction = await repository.Create(data.Name.Trim(), data.EndTime, sellerId.Value);
            return Results.Created($"/api/auctions/{auction.Id}", auction);
        });
    }
}
