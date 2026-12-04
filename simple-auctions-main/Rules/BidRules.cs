using SimpleAuctions.Models;

namespace SimpleAuctions.Rules;

public static class BidRules
{
    public static string? Validate(decimal amount)
    {
        // Krav: budbelopp måste vara positivt. Avslås här med 400
        // istället för att bli ett databasfel (DB-kontrollen
        // ck_bids_amount kvarstår som sista backstoppen).
        if (amount <= 0)
            return "Amount must be greater than zero.";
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

    // Regler: "Ett nytt bud måste vara minst högsta bud + minsta
    // höjning" och "Inga dublettbud" – inget bud får ligga på samma
    // belopp som ett tidigare bud. currentHighest är null = inga bud
    // ännu, vilket inte kontrolleras här (första-bud-regeln är
    // separat). Eftersom varje minsta höjning är > 0 avslås även ett
    // likabud, eftersom amount < currentHighest + höjning.
    public static string? ValidateRaise(decimal amount, decimal? currentHighest, IReadOnlyList<RaiseClass> raiseClasses)
    {
        if (currentHighest is null)
            return null;
        decimal? raise = MinimumRaise(currentHighest.Value, raiseClasses);
        if (raise is null)
            return "No price class is registered for the current highest bid.";
        decimal minimum = currentHighest.Value + raise.Value;
        if (amount < minimum)
            return $"A bid must be at least {minimum:0.00} (highest bid {currentHighest.Value:0.00} plus minimum raise {raise.Value:0.00}).";
        return null;
    }
}
