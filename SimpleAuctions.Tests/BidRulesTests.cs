using SimpleAuctions.Models;
using SimpleAuctions.Rules;
using Xunit;

namespace SimpleAuctions.Tests;

/// <summary>
/// Unit tests for the central bid rules in <see cref="BidRules"/>.
/// The tests pin down the auction rules documented in
/// Documentation/BidRules.md (specification) and Documentation/test-plan.md
/// (test strategy and deviations) at unit level, using the price class
/// table seeded in Database/script.sql. No database or mocks are needed
/// because the rules are pure functions over their parameters.
/// </summary>
public class BidRulesTests
{
    // Price class table as seeded in Database/script.sql:
    // (upper_bound, min_raise)
    private static readonly IReadOnlyList<RaiseClass> RaiseClasses =
    [
        new(25000.00m, 100.00m),
        new(50000.00m, 250.00m),
        new(100000.00m, 500.00m),
        new(250000.00m, 1000.00m),
        new(999999999999.99m, 5000.00m),
    ];

    #region Testdata

    // Notera: decimal är inte ett tillåtet attributargument i C# (CS0182),
    // så teorivärdena levereras via MemberData i stället
    // för [InlineData].

    public static TheoryData<decimal> ValidAmounts => new()
    {
        0.01m,        // Minsta positiva belopp
        1.00m,        // Typiskt bud
        1234.56m,     // Två decimaler
        999999.99m,   // Stort belopp
    };

    public static TheoryData<decimal> ZeroOrNegativeAmounts => new()
    {
        0.00m,        // Noll är inget bud
        -0.01m,       // Minsta negativa belopp
        -1.00m,       // Negativt belopp
    };

    public static TheoryData<decimal> TooManyDecimalsAmounts => new()
    {
        10.005m,      // Minsta extra decimal över två
        10.999m,      // Tre decimaler
        1.0000001m,   // Avvikelse långt bort från två decimaler
    };

    public static TheoryData<decimal, decimal> MinimumRaiseCases
    {
        get
        {
            var data = new TheoryData<decimal, decimal>();
            data.Add(0.00m, 100.00m);         // Under första övre gränsen
            data.Add(24999.99m, 100.00m);     // Strax under första gränsen
            data.Add(25000.00m, 250.00m);     // Exakt på gränsen -> nästa klass (strikt <)
            data.Add(49999.99m, 250.00m);     // Övre delen av andra klassen
            data.Add(99999.99m, 500.00m);     // Strax under tredje gränsen
            data.Add(249999.99m, 1000.00m);   // Övre delen av fjärde klassen
            data.Add(250000.00m, 5000.00m);   // Exakt på gränsen -> sista klassen (strikt <)
            data.Add(1000000.00m, 5000.00m);  // Ovanför alla explicita gränser -> catch-all
            return data;
        }
    }

    #endregion

    #region Validate – beloppsregler för ett bud

    [Theory]
    [MemberData(nameof(ValidAmounts))]
    public void Validate_AcceptsPositiveAmountsWithAtMostTwoDecimals(decimal amount)
        => Assert.Null(BidRules.Validate(amount));

    [Theory]
    [MemberData(nameof(ZeroOrNegativeAmounts))]
    public void Validate_RejectsZeroAndNegativeAmounts(decimal amount)
        => Assert.Equal("Beloppet måste vara större än 0.", BidRules.Validate(amount));

    [Theory]
    [MemberData(nameof(TooManyDecimalsAmounts))]
    public void Validate_RejectsAmountsWithMoreThanTwoDecimals(decimal amount)
        => Assert.Equal("Beloppet får ha högst två decimaler.", BidRules.Validate(amount));

    #endregion

    #region MinimumRaise – prisklasser

    [Theory]
    [MemberData(nameof(MinimumRaiseCases))]
    public void MinimumRaise_ReturnsRaiseForMatchingPriceClass(decimal currentHighest, decimal expected)
        => Assert.Equal(expected, BidRules.MinimumRaise(currentHighest, RaiseClasses));

    [Fact]
    public void MinimumRaise_ReturnsNullWhenNoPriceClassCoversTheAmount()
        => Assert.Null(BidRules.MinimumRaise(1000000.00m, [new RaiseClass(100.00m, 10.00m)]));

    #endregion

    #region ValidateRaise – minsta höjning och dublettbud

    [Fact]
    public void ValidateRaise_AllowsAnyPositiveAmountWhenNoBidsHaveBeenPlaced()
        => Assert.Null(BidRules.ValidateRaise(1.00m, null, RaiseClasses));

    [Fact]
    public void ValidateRaise_RejectsBidBelowHighestPlusMinimumRaise()
    {
        // Högsta bud 25000.00 -> klass under 50000 -> minsta höjning 250.00.
        var message = BidRules.ValidateRaise(25249.99m, 25000.00m, RaiseClasses);

        // Notera: exakt meddelandeformat innehåller tal som formateras
        // med serverns kultur (sv-SE -> "25250,00", invariant -> "25250.00"),
        // därför verifieras bara prefixet (se avvikelse A3 i testplanen).
        Assert.StartsWith("Ett bud måste vara minst", message);
    }

    [Fact]
    public void ValidateRaise_RejectsDuplicateBid()
    {
        // Reglerna "Inga dublettbud" + "minst högsta bud + minsta höjning":
        // ett bud på exakt samma belopp som högsta bud måste avslås.
        var message = BidRules.ValidateRaise(25000.00m, 25000.00m, RaiseClasses);

        Assert.StartsWith("Ett bud måste vara minst", message);
    }

    [Fact]
    public void ValidateRaise_AcceptsBidExactlyAtTheMinimum()
    {
        // 25000.00 + 250.00 = 25250.00 är det lägsta accepterade budet.
        Assert.Null(BidRules.ValidateRaise(25250.00m, 25000.00m, RaiseClasses));
    }

    [Fact]
    public void ValidateRaise_RejectsWhenNoPriceClassIsRegistered()
    {
        var message = BidRules.ValidateRaise(25250.00m, 25000.00m, []);

        Assert.Equal("Ingen prisklass är registrerad för det högsta budet.", message);
    }

    #endregion

    // Regel B7 (TDD): bud godtas endast medan auktionen är pågående –
    // alltså efter start, före slut och inte avbruten.
    private static readonly DateTimeOffset StartTime = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset EndTime = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    #region ValidateTiming (regel B7)

    [Fact]
    public void ValidateTiming_AllowsBidWhileAuctionIsActive()
    {
        // start < now < end_time och inte avbruten -> inget fel.
        Assert.Null(BidRules.ValidateTiming(EndTime.AddMinutes(-1), StartTime, EndTime, cancelled: false));
    }

    [Fact]
    public void ValidateTiming_AllowsBidExactlyAtStartTime()
    {
        // Gränsvärde: exakt på startstämpeln har auktionen startat (S2).
        Assert.Null(BidRules.ValidateTiming(StartTime, StartTime, EndTime, cancelled: false));
    }

    [Fact]
    public void ValidateTiming_RejectsBidBeforeStartTime()
    {
        // Upcoming-auktion tar inte emot bud (seed: "auktion 4 upcoming,
        // bud avslås med 400").
        Assert.Equal("Auktionen har inte startat.", BidRules.ValidateTiming(StartTime.AddMinutes(-1), StartTime, EndTime, cancelled: false));
    }

    [Fact]
    public void ValidateTiming_RejectsBidExactlyAtEndTime()
    {
        // Gränsvärde: exakt på sluttidstämpeln är auktionen avslutad (S1).
        Assert.Equal("Auktionen har avslutats.", BidRules.ValidateTiming(EndTime, StartTime, EndTime, cancelled: false));
    }

    [Fact]
    public void ValidateTiming_RejectsBidAfterEndTime()
    {
        Assert.Equal("Auktionen har avslutats.", BidRules.ValidateTiming(EndTime.AddSeconds(1), StartTime, EndTime, cancelled: false));
    }

    [Fact]
    public void ValidateTiming_RejectsBidOnCancelledAuction()
    {
        // Även inom fönstret tar en avbruten auktion inte emot bud.
        Assert.Equal("Auktionen har avbrutits.", BidRules.ValidateTiming(EndTime.AddMinutes(-1), StartTime, EndTime, cancelled: true));
    }

    [Fact]
    public void ValidateTiming_PrefersCancelledMessageWhenBothApply()
    {
        // Avbrytning är slutgiltig: meddelandet speglar orsaken till att
        // budgivningen stängts, oavsett om sluttiden också passerats.
        Assert.Equal("Auktionen har avbrutits.", BidRules.ValidateTiming(EndTime.AddMinutes(5), StartTime, EndTime, cancelled: true));
    }

    #endregion

    #region ValidateFirstBid (regel B4)

    [Fact]
    public void ValidateFirstBid_AcceptsBidExactlyAtStartPrice()
    {
        // Gränsvärde (seed: auktion 1:s första bud är exakt startpriset
        // 10000.00 och godkänns): första budet får vara = startpriset.
        Assert.Null(BidRules.ValidateFirstBid(10000.00m, 10000.00m));
    }

    [Fact]
    public void ValidateFirstBid_AcceptsBidAboveStartPrice()
    {
        Assert.Null(BidRules.ValidateFirstBid(10500.00m, 10000.00m));
    }

    [Fact]
    public void ValidateFirstBid_RejectsBidBelowStartPrice()
    {
        var message = BidRules.ValidateFirstBid(9999.99m, 10000.00m);
        Assert.Equal("Första budet måste vara minst startpriset (10000.00 kr).", message);
    }

    [Fact]
    public void ValidateFirstBid_AllowsAnyPositiveBidWhenStartPriceIsZero()
    {
        // start_price = 0 (tillåtet av schemat) -> första budet kräver
        // bara att det är positivt (beloppsvalideringen gör det).
        Assert.Null(BidRules.ValidateFirstBid(10.00m, 0.00m));
    }

    #endregion

    #region ValidateSelfBid (regel B8)

    [Fact]
    public void ValidateSelfBid_AllowsOtherUser()
    {
        Assert.Null(BidRules.ValidateSelfBid(isSeller: false));
    }

    [Fact]
    public void ValidateSelfBid_RejectsSeller()
    {
        Assert.Equal("Säljaren kan inte lägga bud på egen auktion.", BidRules.ValidateSelfBid(isSeller: true));
    }

    #endregion
}

