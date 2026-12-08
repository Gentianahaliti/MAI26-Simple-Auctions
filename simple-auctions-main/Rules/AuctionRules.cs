namespace SimpleAuctions.Rules;

public static class AuctionRules
{
    // NAH - Rule 13: End time has to be in the future
    // True if end timei s later than now, otherwise false
    public static bool IsEndTimeInFuture(DateTimeOffset endTime, DateTimeOffset now)
    {
        if (endTime > now)
            return true;
        else return false;
    }
}