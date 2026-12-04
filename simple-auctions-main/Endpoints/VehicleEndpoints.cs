using SimpleAuctions.DTOs;
using SimpleAuctions.Repositories;

namespace SimpleAuctions.Endpoints;

public static class VehicleEndpoints
{
    public static void MapVehicleEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api");
        // Alla inloggade användare får registrera fordon (A1) – de är
        // förutsättningen för att skapa auktioner.
        group.MapPost("/vehicles", async (CreateVehicleDto data, HttpContext context,
            VehicleRepository vehicles) =>
        {
            if (context.Session.GetInt32("UserId") is null)
                return Results.Unauthorized();
            string brand = data.Brand?.Trim() ?? "";
            string model = data.Model?.Trim() ?? "";
            string description = data.Description?.Trim() ?? "";
            int currentYear = DateTime.UtcNow.Year;
            if (brand.Length == 0 || brand.Length > 100
                || model.Length == 0 || model.Length > 100
                || description.Length > 1000
                || data.Year < 1900 || data.Year > currentYear)
                return Results.BadRequest(new { message = $"brand (1–100), model (1–100), description (max 1000) and year (1900–{currentYear}) are required." });
            var category = await vehicles.GetCategory(data.CategoryId);
            if (category is null)
                return Results.NotFound(new { message = "Category not found." });
            var vehicle = await vehicles.Create(brand, model, description, data.Year, data.CategoryId);
            return Results.Created($"/api/vehicles/{vehicle.Id}", vehicle);
        });
        // Offentlig: klientsidorna behöver kategorierna (och deras
        // minimipriser för startpris) för att skapa fordon och auktioner.
        group.MapGet("/vehicle-categories", async (VehicleRepository vehicles) =>
            Results.Ok(await vehicles.GetAllCategories()));
    }
}