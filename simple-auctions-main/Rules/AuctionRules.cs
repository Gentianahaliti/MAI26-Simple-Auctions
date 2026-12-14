namespace SimpleAuctions.Rules;

public static class AuctionRules
{
    public static string? ValidateTimes(DateTimeOffset? startTime, DateTimeOffset endTime)
    {
        if (startTime is null)
            return "Start time is required.";

        if (startTime >= endTime)
            return "Start time must be before end time.";

        return null;
    }
    public const int NameMaxLength = 200;

    // NAH - Rule 12: Name must be within 1–200 characters long after trim.
    public static string? ValidateName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "Name is required.";
        if (name.Trim().Length > NameMaxLength)
            return $"Name must be at most {NameMaxLength} characters.";
        return null;
    }

    // NAH - Rule 13: End time has to be in the future
    // True if end timei s later than now, otherwise false
    public static bool IsEndTimeInFuture(DateTimeOffset endTime, DateTimeOffset now)
    {
        if (endTime > now)
            return true;
        else return false;
    }

     // F2: en auktion kan bara avbrytas om den varken är avbruten eller avslutad.
    // Avslutad när nu >= sluttid. Ej påbörjade och pågående auktioner kan avbrytas.
    public static bool CanBeCancelled(DateTimeOffset endTime, DateTimeOffset? cancelledAt, DateTimeOffset now) =>
        cancelledAt is null && now < endTime;

    // C1: Exakt en status: cancelled, upcoming, active eller ended
    public static string GetStatus(
        DateTimeOffset startTime,
        DateTimeOffset endTime,
        DateTimeOffset? cancelledAt,
        DateTimeOffset now)
    {
        if (cancelledAt is not null)
            return "cancelled";
        if (now < startTime)
            return "upcoming";
        if (now < endTime)
            return "active";
        return "ended";
    }
}


