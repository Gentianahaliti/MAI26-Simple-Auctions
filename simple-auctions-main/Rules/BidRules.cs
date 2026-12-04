using SimpleAuctions.Models;

namespace SimpleAuctions.Rules;

public static class BidRules
{
    public static string? Validate(decimal amount)
    {
        if (decimal.Round(amount, 2) != amount)
            return "Amount must have at most two decimal places.";
        return null;
    }

    // Regler: "Minsta höjning bestäms av en fast tabell per prisklass".
    // Prisklasstabellen (bid_raise_classes) hämtas från databasen och
    // skicks in som parameter, så att regeln kan testas utan databas.
    // Prisklassen är den första raden vars upper_bound är större än
    // det aktuella högsta budet; ingen rad matchar -> null.
    public static decimal? MinimumRaise(decimal currentHighest, IReadOnlyList<RaiseClass> raiseClasses)
    {
        foreach (var klass in raiseClasses)
            if (currentHighest < klass.UpperBound)
                return klass.MinRaise;
        return null;
    }
}
