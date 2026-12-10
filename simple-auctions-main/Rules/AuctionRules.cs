namespace SimpleAuctions.Rules;

public static class AuctionRules
{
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
}