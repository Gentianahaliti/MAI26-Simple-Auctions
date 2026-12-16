using SimpleAuctions.DTOs;
using SimpleAuctions.Repositories;
using SimpleAuctions.Rules;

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
            var highest = history.FirstOrDefault();
            return Results.Ok(new
            {
                auction.Id,
                auction.Name,
                auction.EndTime,
                auction.SellerId,
                auction.Category,
                ended,
                currentPrice = highest?.Amount,
                winnerId = ended ? highest?.BuyerId : null,
                bids = history
            });
        });
        group.MapPost("", async (CreateAuctionDto data, HttpContext context, AuctionRepository repository) =>
        {
            int? sellerId = context.Session.GetInt32("UserId");
            if (sellerId is null) return Results.Unauthorized();

            if (string.IsNullOrWhiteSpace(data.Category))
                return Results.BadRequest(new { message = "Category is required." });
            if (!VehicleCategoryRules.TryGetDatabaseCategory(data.Category, out string databaseCategory))
                return Results.BadRequest(new
                {
                    message = "Category must be one of: Bilar, Yrkesfordon, Sportbil, Personbil."
                });

            if (string.IsNullOrWhiteSpace(data.Name) || data.Name.Trim().Length > 200
                || data.StartTime is null || data.EndTime is null
                || data.StartTime.Value.Year < 1000
                || data.EndTime.Value <= DateTimeOffset.UtcNow || data.EndTime.Value.Year < 1000
                || data.StartTime.Value >= data.EndTime.Value
                || data.StartPrice is null || data.StartPrice.Value <= 0
                || string.IsNullOrWhiteSpace(data.Brand) || data.Brand.Trim().Length > 100
                || string.IsNullOrWhiteSpace(data.Model) || data.Model.Trim().Length > 100
                || string.IsNullOrWhiteSpace(data.Description) || data.Description.Trim().Length > 2000
                || data.Year is null or < 1900 or > 2100)
                return Results.BadRequest(new
                {
                    message = "Name, startTime, future endTime, non-negative startPrice, brand, model, description, and a year from 1900 through 2100 are required."
                });

            var auction = await repository.Create(
                data.Name.Trim(),
                data.StartTime.Value,
                data.EndTime.Value,
                data.StartPrice.Value,
                data.Brand.Trim(),
                data.Model.Trim(),
                data.Description.Trim(),
                data.Year.Value,
                databaseCategory,
                sellerId.Value);
            return Results.Created($"/api/auctions/{auction.Id}", auction);
        });
    }
}
