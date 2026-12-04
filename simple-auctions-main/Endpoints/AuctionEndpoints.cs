using SimpleAuctions.DTOs;
using MySqlConnector;
using SimpleAuctions.Models;
using SimpleAuctions.Rules;
using SimpleAuctions.Repositories;

namespace SimpleAuctions.Endpoints;

public static class AuctionEndpoints
{
    public static void MapAuctionEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/auctions");
        // Listendpoint med filtrering på status och kategori samt sort.
        // status: upcoming|active|ended|cancelled (AuctionRules.ValidStatuses),
        // sort: newest|endingSoon|endingLatest|priceAsc|priceDesc
        // (AuctionRules.ValidSorts). Ospecificerade parametrar = inget
        // filter, default-sort = newest.
        group.MapGet("", async (string? status, int? categoryId, string? sort, AuctionRepository repository) =>
        {
            if (status is not null && !AuctionRules.IsValidStatus(status))
                return Results.BadRequest(new { message = $"status must be one of: {string.Join(", ", AuctionRules.ValidStatuses)}." });
            if (sort is not null && !AuctionRules.IsValidSort(sort))
                return Results.BadRequest(new { message = $"sort must be one of: {string.Join(", ", AuctionRules.ValidSorts)}." });
            return Results.Ok(ToListResponse(await repository.GetList(status, categoryId, sort)));
        });
        // Egna auktioner (säljarsyn), alla statusar, inkl. utan bud.
        // Mappar före /{id:int} för tydlighet.
        group.MapGet("/my", async (HttpContext context, AuctionRepository repository) =>
        {
            int? userId = context.Session.GetInt32("UserId");
            if (userId is null) return Results.Unauthorized();
            return Results.Ok(ToListResponse(await repository.GetList(null, null, null, sellerId: userId.Value)));
        });
        // Auktioner användaren har lagt bud i, oavsett status.
        group.MapGet("/my-bids", async (HttpContext context, AuctionRepository repository) =>
        {
            int? userId = context.Session.GetInt32("UserId");
            if (userId is null) return Results.Unauthorized();
            return Results.Ok(ToListResponse(await repository.GetList(null, null, null, buyerId: userId.Value)));
        });
        group.MapGet("/{id:int}", async (int id, AuctionRepository auctions, BidRepository bids, VehicleRepository vehicles) =>
        {
            var auction = await auctions.GetById(id);
            if (auction is null) return Results.NotFound();
            var vehicle = await vehicles.GetById(auction.VehicleId);
            var category = vehicle is null ? null : await vehicles.GetCategory(vehicle.VehicleCategoryId);
            var history = await bids.GetByAuction(id);
            var now = DateTimeOffset.UtcNow;
            string status = AuctionRules.Status(now, auction.StartTime, auction.EndTime, auction.CancelledAt is not null);
            var highest = history.FirstOrDefault();
            // Regler: "Avslutad auktion utan bud är osåld, och med bud
            // såld. Avbruten auktion har ingen vinnare." sold härleds
            // här och lagras inte som egen kolumn: en auktion är såld
            // endast om den är avslutad, inte avbruten och har minst
            // ett bud. Vinnaren (högsta bud) visas endast för en såld
            // auktion. Utan bud är "aktuellt pris" startpriset.
            bool sold = status is "ended" && highest is not null;
            return Results.Ok(new
            {
                auction.Id, auction.Name,
                vehicle = vehicle is null ? null : new
                {
                    id = vehicle.Id, vehicle.Brand, vehicle.Model, vehicle.Year,
                    description = vehicle.Description,
                    categoryId = vehicle.VehicleCategoryId,
                    categoryName = category?.Name
                },
                status,
                auction.StartTime, auction.EndTime, auction.StartPrice, auction.SellerId,
                cancelledAt = auction.CancelledAt, sold,
                currentPrice = highest?.Amount ?? auction.StartPrice,
                winnerId = sold ? (int?)highest!.BuyerId : null,
                bids = history
            });
        });
        // Admin-åtgärd (A3): avbryt en pågående auktion. Kräver
        // inloggning OCH admin-flaggan i sessionen (satt vid inloggning).
        group.MapPost("/{id:int}/cancel", async (int id, HttpContext context, AuctionRepository repository) =>
        {
            int? userId = context.Session.GetInt32("UserId");
            if (userId is null) return Results.Unauthorized();
            if (context.Session.GetInt32("IsAdmin") != 1)
                return Results.Json(new { message = "Admin rights are required." },
                    statusCode: StatusCodes.Status403Forbidden);
            var auction = await repository.GetById(id);
            if (auction is null) return Results.NotFound();
            var now = DateTimeOffset.UtcNow;
            // Bara en *pågående* auktion kan avbrytas (AuctionRules).
            if (!AuctionRules.CanCancel(now, auction.StartTime, auction.EndTime, auction.CancelledAt is not null))
                return Results.Conflict(new { message = "Only an ongoing auction can be cancelled." });
            // Repositoryns villkorsstyrda UPDATE är den sista
            // skyddslinjen mot ett race vid sluttiden.
            if (!await repository.Cancel(id, now))
                return Results.Conflict(new { message = "The auction is no longer ongoing." });
            return Results.Ok(new { id, cancelledAt = now });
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

    // Mappar listrader till svar. Statusen härleds i endpointen via
    // AuctionRules.Status – en enda källa för statuslogiken (schemat
    // lagrar bara rådata: start_time, end_time, cancelled_at).
    private static List<object> ToListResponse(List<AuctionListRow> rows)
    {
        var now = DateTimeOffset.UtcNow;
        return rows.Select(r => new
        {
            r.Id, r.Name,
            vehicle = new
            {
                brand = r.VehicleBrand, model = r.VehicleModel, year = r.VehicleYear,
                description = r.VehicleDescription,
                categoryId = r.CategoryId, categoryName = r.CategoryName
            },
            status = AuctionRules.Status(now, r.StartTime, r.EndTime, r.CancelledAt is not null),
            r.StartTime, r.EndTime, r.StartPrice, r.SellerId,
            r.CurrentPrice, r.BidCount,
            cancelledAt = r.CancelledAt
        }).Cast<object>().ToList();
    }
}
