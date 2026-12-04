using System.Globalization;

namespace SimpleAuctions.Rules;

// Belopp i felmeddelanden formateras alltid invariant (decimaltecken
// = punkt) så att meddelandena blir deterministiska oavsett serverns
// kultur. En sv-SE-kultur skulle annars ge "10000,00" i stället för
// "10000.00" – en miljöberoende instabilitet som upptäcktes när
// commit 3:s enhetstester kördes på en sv-SE-maskin.
internal static class Money
{
    public static string Kr(decimal value)
        => value.ToString("0.00", CultureInfo.InvariantCulture);
}