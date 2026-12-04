using SimpleAuctions.DTOs;
using MySqlConnector;
using SimpleAuctions.Rules;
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
        group.MapPost("", async (CreateAuctionDto data, HttpContext context, AuctionRepository repository,
            VehicleRepository vehicles) =>
        {
            int? sellerId = context.Session.GetInt32("UserId");
            if (sellerId is null) return Results.Unauthorized();
            // Alla inloggade användare får skapa auktioner (A1);
            // admin krävs endast för avbrytning (A3).
            if (string.IsNullOrWhiteSpace(data.Name) || data.Name.Trim().Length > 200)
                return Results.BadRequest(new { message = "Name (1–200 characters) is required." });
            var vehicle = await vehicles.GetById(data.VehicleId);
            if (vehicle is null)
                return Results.NotFound(new { message = "Vehicle not found." });
            // Ett fordon får högst en auktion (A2).
            if (await vehicles.IsAuctioned(data.VehicleId))
                return Results.Conflict(new { message = "Vehicle has already been auctioned." });
            // Fönsterregler: start >= nu, slut > start (AuctionRules).
            var windowError = AuctionRules.ValidateWindow(DateTimeOffset.UtcNow, data.StartTime, data.EndTime);
            if (windowError is not null)
                return Results.BadRequest(new { message = windowError });
            // Startpriset får inte ligga under kategorins minimum (A4).
            var category = await vehicles.GetCategory(vehicle.VehicleCategoryId);
            if (category is null)
                return Results.BadRequest(new { message = "Vehicle category not found." });
            var priceError = AuctionRules.ValidateStartPrice(data.StartPrice, category.MinStartPrice);
            if (priceError is not null)
                return Results.BadRequest(new { message = priceError });
            try
            {
                var auction = await repository.Create(data.Name.Trim(), data.VehicleId, data.StartTime, data.EndTime, data.StartPrice, sellerId.Value);
                return Results.Created($"/api/auctions/{auction.Id}", auction);
            }
            // Race: ett annat anrop kan ha skapat auktionen för samma
            // fordon mellan IsAuctioned och INSERT – den unika
            // tabellnyckeln uq_auctions_vehicle är den sista skyddslinjen.
            catch (MySqlException ex) when (ex.Number == 1062)
            {
                return Results.Conflict(new { message = "Vehicle has already been auctioned." });
            }
        });
    }
}
