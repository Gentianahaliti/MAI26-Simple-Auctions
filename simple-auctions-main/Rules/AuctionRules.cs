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
}
