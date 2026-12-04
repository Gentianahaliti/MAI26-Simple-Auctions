namespace SimpleAuctions.Rules;

// Renna regler för auktionsfönstret, startpris, admin-avbrytning och
// statusavledning. Enhets-testade i SimpleAuctions.Tests/AuctionRulesTests.cs
// (TDD, commit 3). Statusavledningen speglar kommentaren i
// Database/script.sql:
//   cancelled_at IS NOT NULL => cancelled
//   now <  start_time        => upcoming
//   now >= end_time          => ended
//   annars                   => active

public static class AuctionRules
{
    // Skapa auktion: fönstret måste ha positiv längd (schemat:
    // ck_auctions_window: end_time > start_time) och inte ha påbörjats.
    public static string? ValidateWindow(DateTimeOffset now, DateTimeOffset startTime, DateTimeOffset endTime)
    {
        if (endTime <= startTime)
            return "Sluttiden måste vara efter starttiden.";
        if (startTime < now)
            return "Starttiden måste vara i framtiden.";
        return null;
    }

    // Startpris: aldrig negativt, högst två decimaler, och inte lägre än
    // kategorins minimipris (vehicle_categories.min_start_price;
    // script.sql: "En auktions startpris får inte ligga under
    // kategorins minimum (valideras av applikationen)").
    public static string? ValidateStartPrice(decimal startPrice, decimal minCategoryPrice)
    {
        if (startPrice < 0)
            return "Startpriset kan inte vara negativt.";
        if (decimal.Round(startPrice, 2) != startPrice)
            return "Startpriset får ha högst två decimaler.";
        if (startPrice < minCategoryPrice)
            return $"Startpriset måste vara minst {Money.Kr(minCategoryPrice)} kr (kategoriminimum).";
        return null;
    }

    // Admin-avbrytning (A3): endast en *pågående* auktion kan avbrytas.
    // Avbruten auktion kan inte avbrytas igen, ej påbörjad har ingen
    // pågående budgivning, avslutad är i slutgiltigt tillstånd.
    public static bool CanCancel(DateTimeOffset now, DateTimeOffset startTime, DateTimeOffset endTime, bool cancelled)
        => !cancelled && now >= startTime && now < endTime;

    // Härledd status (lagras inte som kolumn). Ordningen följer schemat:
    // cancelled har företräde framför alla andra.
    public static string Status(DateTimeOffset now, DateTimeOffset startTime, DateTimeOffset endTime, bool cancelled)
    {
        if (cancelled)
            return "cancelled";
        if (now < startTime)
            return "upcoming";
        if (now >= endTime)
            return "ended";
        return "active";
    }
}
