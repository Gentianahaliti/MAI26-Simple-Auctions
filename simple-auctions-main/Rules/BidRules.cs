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
            return "Beloppet måste vara större än 0.";
        if (decimal.Round(amount, 2) != amount)
            return "Beloppet får ha högst två decimaler.";
        return null;
    }

    // Regel B7: "Bud godtas endast medan auktionen är pågående."
    // Avbrytning är slutgiltig och rapporteras först; en auktion är
    // avslutad när UtcNow >= end_time (regel S1). Kallas i
    // BidRepository.Create *inom* transaktionen, mot den låsta
    // auktionsraden, så att gränsfall vid sluttid inte kan race:a.
    public static string? ValidateTiming(DateTimeOffset now, DateTimeOffset endTime, bool cancelled)
    {
        if (cancelled)
            return "Auktionen har avbrutits.";
        if (now >= endTime)
            return "Auktionen har avslutats.";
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
            return "Ingen prisklass är registrerad för det högsta budet.";
        decimal minimum = currentHighest.Value + raise.Value;
        if (amount < minimum)
            return $"Ett bud måste vara minst {minimum:0.00} kr (högsta bud {currentHighest.Value:0.00} kr plus minsta höjning {raise.Value:0.00} kr).";
        return null;
    }
}
