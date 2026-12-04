namespace SimpleAuctions.DTOs;

public record CreateVehicleDto(string Brand, string Model, string Description, int Year, int CategoryId);