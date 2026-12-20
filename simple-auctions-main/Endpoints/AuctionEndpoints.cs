using SimpleAuctions.DTOs;
using SimpleAuctions.Repositories;
using SimpleAuctions.Rules;
namespace SimpleAuctions.Endpoints;

public static class AuctionEndpoints
{
    public static void MapAuctionEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/auctions");
        group.MapGet("", async (string? status, string? sort, string? category, AuctionRepository repository) =>
        {
            try
            {
                return Results.Ok(await repository.GetAll(sort ?? "newest", status, category));
            }
            catch (ArgumentOutOfRangeException exception)
            {
                string message = exception.ParamName switch
                {
                    "status" => "Unknown status option.",
                    "category" => "Unknown category option.",
                    _ => "Unknown sort option."
                };
                return Results.BadRequest(new { message });
            }
        });
        group.MapGet("/mine", GetMine);
        group.MapGet("/my-bids", GetMyBids);
        group.MapGet("/{id:int}", async (int id, AuctionRepository auctions, BidRepository bids) =>
        {
            var auction = await auctions.GetById(id);
            if (auction is null) return Results.NotFound();
            var history = await bids.GetByAuction(id);
            var now = DateTimeOffset.UtcNow;
            string status = AuctionRules.GetStatus(auction.StartTime, auction.EndTime, auction.CancelledAt, now);
            bool ended = status == "ended";
            var highest = BidRules.HighestBid(history);
            return Results.Ok(new
            {
                auction.Id,
                auction.Name,
                auction.StartTime,
                auction.EndTime,
                auction.SellerId,
                auction.Category,
                status,
                ended,
                currentPrice = highest?.Amount,
                winnerId = ended ? highest?.BuyerId : null,
                bids = history
            });
        });
        // F1/F2: bara admin får avbryta en auktion (401 utloggad, 403 icke-admin, 404 okänd auktion,
        // 409 om auktionen redan är avslutad eller avbruten).
        group.MapPost("/{id:int}/cancel", async (int id, HttpContext context, UserRepository users,
            AuctionRepository auctions) =>
        {
            int? userId = context.Session.GetInt32("UserId");
            if (userId is null) return Results.Unauthorized();
            var user = await users.GetById(userId.Value);
            if (user is null) return Results.Unauthorized();
            if (!user.IsAdmin) return Results.StatusCode(403);
            return await auctions.Cancel(id, DateTimeOffset.UtcNow) switch
            {
                CancelResult.Cancelled => Results.NoContent(),
                CancelResult.NotFound => Results.NotFound(),
                _ => Results.Conflict(new { message = "Only auctions that are not already ended or cancelled can be cancelled." })
            };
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

            // Start time is required and must be before the end time
            var timeError = AuctionRules.ValidateTimes(data.StartTime, data.EndTime);
            if (timeError is not null)
                return Results.BadRequest(new { message = timeError });

            // Rule B2: start price is required, greater than 0, with at most two decimals
            string? startPriceError = AuctionRules.ValidateStartPrice(data.StartPrice);
            if (startPriceError is not null)
                return Results.BadRequest(new { message = startPriceError });

            // Rule B1: description is required, at most 2000 characters after trim
            string? descriptionError = AuctionRules.ValidateDescription(data.Description);
            if (descriptionError is not null)
                return Results.BadRequest(new { message = descriptionError });

            // Rule B5: model is required, at most 100 characters after trim
            string? modelError = AuctionRules.ValidateModel(data.Model);
            if (modelError is not null)
                return Results.BadRequest(new { message = modelError });

            // Rule B6: year is required and must be between 1900 and next year
            string? yearError = AuctionRules.ValidateYear(data.Year, now);
            if (yearError is not null)
                return Results.BadRequest(new { message = yearError });

            if (string.IsNullOrWhiteSpace(data.Brand) || data.Brand.Trim().Length > 100)
                return Results.BadRequest(new { message = "Brand is required and must be at most 100 characters." });

            if (string.IsNullOrWhiteSpace(data.Category))
                return Results.BadRequest(new { message = "Category is required." });
            if (!VehicleCategoryRules.TryGetDatabaseCategory(data.Category, out string databaseCategory))
                return Results.BadRequest(new { message = "Category must be one of: Bilar, Yrkesfordon, Sportbil, Personbil." });

            var auction = await repository.Create(
                data.Name.Trim(), data.StartTime!.Value, data.EndTime, data.StartPrice!.Value,
                data.Brand.Trim(), data.Model!.Trim(), data.Description!.Trim(), data.Year!.Value,
                databaseCategory, sellerId.Value);
            return Results.Created($"/api/auctions/{auction.Id}", auction);
        });
    }

    public static async Task<IResult> GetMine(HttpContext context, AuctionRepository repository)
    {
        int? sellerId = context.Session.GetInt32("UserId");
        if (sellerId is null) return Results.Unauthorized();
        return Results.Ok(await repository.GetBySeller(sellerId.Value));
    }

    public static async Task<IResult> GetMyBids(HttpContext context, AuctionRepository repository)
    {
        int? bidderId = context.Session.GetInt32("UserId");
        if (bidderId is null) return Results.Unauthorized();
        return Results.Ok(await repository.GetByBidder(bidderId.Value));
    }
}
