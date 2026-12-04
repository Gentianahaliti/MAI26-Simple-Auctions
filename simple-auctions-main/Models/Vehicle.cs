namespace SimpleAuctions.Models;

// Fordonet som auktioneras ut. Märke, modell, beskrivning, årgång och
// kategori hör till fordonet (inte till auktionen). Ett fordon
// auktioneras i högst en auktion (uq_auctions_vehicle).
public record Vehicle(int Id, string Brand, string Model, string Description, int Year, int VehicleCategoryId);