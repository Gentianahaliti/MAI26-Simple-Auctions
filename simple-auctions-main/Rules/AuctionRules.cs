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
}