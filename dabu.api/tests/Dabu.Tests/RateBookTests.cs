using Dabu.Core.Ledger;
using Dabu.Core.Money;

namespace Dabu.Tests;

public sealed class RateBookTests
{
    private static readonly DateOnly Today = new(2026, 12, 17);

    private static readonly ExchangeRate[] Ecb =
    [
        new("EUR", "INR", Today, 98.864m, RateSource.Fetched),
        new("EUR", "USD", Today, 1.0412m, RateSource.Fetched),
        new("EUR", "GBP", Today, 0.83848m, RateSource.Fetched),
        new("EUR", "JPY", Today, 172.65m, RateSource.Fetched),
    ];

    [Theory]
    [InlineData(10000L, "EUR", "INR", 988640L)]
    [InlineData(10000L, "USD", "INR", 949520L)]
    [InlineData(1000L, "JPY", "INR", 57263L)]
    [InlineData(10000L, "INR", "JPY", 175L)]
    [InlineData(10000L, "GBP", "USD", 12418L)]
    [InlineData(-250000L, "INR", "USD", -2633L)]
    public void ConversionsRespectEachCurrencysDecimals(long minorUnits, string from, string to, long expected)
    {
        var converted = new RateBook(Ecb).Convert(minorUnits, from, to, Today);

        Assert.Equal(expected, converted!.MinorUnits);
    }

    [Fact]
    public void TheSameCurrencyNeedsNoRate()
    {
        var converted = new RateBook([]).Convert(12345, "INR", "INR", Today);

        Assert.Equal(12345, converted!.MinorUnits);
        Assert.Null(converted.RateUsed);
    }

    [Fact]
    public void AMissingRateIsReportedAndNeverTreatedAsOne()
    {
        Assert.Null(new RateBook(Ecb).Convert(1000, "KWD", "INR", Today));
        Assert.Null(new RateBook([]).Convert(1000, "USD", "INR", Today));
    }

    [Fact]
    public void AManualRateFillsAGapInBothDirections()
    {
        var book = new RateBook([.. Ecb, new ExchangeRate("KWD", "INR", Today, 286.5m, RateSource.Manual)]);

        Assert.Equal(28650, book.Convert(1000, "KWD", "INR", Today)!.MinorUnits);
        Assert.Equal(3490, book.Convert(100000, "INR", "KWD", Today)!.MinorUnits);
    }

    [Fact]
    public void AManualRateWinsOnTheSameDayButANewerFetchedRateWinsLater()
    {
        var manual = new ExchangeRate("USD", "INR", Today, 90m, RateSource.Manual);
        var sameDay = new RateBook([.. Ecb, manual]);
        var nextDay = new RateBook([manual, new ExchangeRate("USD", "INR", Today.AddDays(1), 95m, RateSource.Fetched)]);

        Assert.Equal(RateSource.Manual, sameDay.Find("USD", "INR", Today)!.Source);
        Assert.Equal(95m, nextDay.Find("USD", "INR", Today.AddDays(1))!.Rate);
    }

    [Fact]
    public void RatesFromAfterTheDateAreIgnored()
    {
        var book = new RateBook([new ExchangeRate("USD", "INR", Today.AddDays(1), 95m, RateSource.Fetched)]);

        Assert.Null(book.Convert(100, "USD", "INR", Today));
    }

    [Fact]
    public void ACrossRateIsDatedByItsOlderLeg()
    {
        var book = new RateBook([
            new ExchangeRate("EUR", "USD", Today.AddDays(-3), 1.04m, RateSource.Fetched),
            new ExchangeRate("EUR", "INR", Today, 98m, RateSource.Fetched)]);

        Assert.Equal(Today.AddDays(-3), book.Find("USD", "INR", Today)!.On);
    }

    [Fact]
    public void HalvesRoundToEven()
    {
        var book = new RateBook([new ExchangeRate("GBP", "USD", Today, 1.0025m, RateSource.Manual)]);

        Assert.Equal(50, book.Convert(50, "GBP", "USD", Today)!.MinorUnits);
    }

    [Theory]
    [InlineData("98.864", 10, 988640000000L)]
    [InlineData("0.0000000001", 10, 1L)]
    [InlineData("12.345", 8, 1234500000L)]
    public void FixedPointReadsExactly(string text, int scale, long expected)
    {
        Assert.True(FixedPoint.TryParse(text, scale, out var scaled));
        Assert.Equal(expected, scaled);
        Assert.Equal(text, FixedPoint.Format(scaled, scale));
    }

    [Theory]
    [InlineData("1.00000000001", 10)]
    [InlineData("-1", 10)]
    [InlineData("1,5", 8)]
    public void FixedPointRefusesWhatItCannotHold(string text, int scale)
    {
        Assert.False(FixedPoint.TryParse(text, scale, out _));
    }

    [Fact]
    public void AHoldingIsWorthQuantityTimesPriceRoundedToTheCurrency()
    {
        Assert.True(FixedPoint.TryParse("12.345", FixedPoint.QuantityScale, out var units));
        Assert.True(FixedPoint.TryParse("1234.5678", FixedPoint.QuantityScale, out var price));
        var holding = new Holding(Guid.CreateVersion7(), Guid.CreateVersion7(), "Index fund", units, price, Today, DateTimeOffset.UnixEpoch);

        Assert.Equal(1524074, holding.ValueIn(Currencies.Find("INR")));
        Assert.Equal(15241, holding.ValueIn(Currencies.Find("JPY")));
    }

    [Fact]
    public void NetWorthSplitsAssetsFromLiabilitiesAndListsMissingRates()
    {
        var household = Guid.CreateVersion7();
        var owner = Guid.CreateVersion7();
        Account Make(string name, AccountKind kind, string currency) =>
            new(Guid.CreateVersion7(), household, owner, name, kind, currency, DateTimeOffset.UnixEpoch, null);
        var savings = Make("Savings", AccountKind.Bank, "INR");
        var dollars = Make("Dollars", AccountKind.Bank, "USD");
        var loan = Make("Car loan", AccountKind.Loan, "INR");
        var dirhams = Make("Dirhams", AccountKind.Bank, "AED");
        var closed = Make("Old", AccountKind.Bank, "INR") with { ClosedAt = DateTimeOffset.UnixEpoch };
        AccountBalance[] balances =
        [
            new(savings.Id, "INR", 10000000),
            new(dollars.Id, "USD", 10000),
            new(loan.Id, "INR", -5000000),
            new(dirhams.Id, "AED", 50000),
            new(closed.Id, "INR", 999),
        ];

        var report = NetWorth.Calculate([savings, dollars, loan, dirhams, closed], balances, [], new RateBook(Ecb), "INR", Today);

        Assert.Equal(10000000 + 949520, report.Assets);
        Assert.Equal(-5000000, report.Liabilities);
        Assert.Equal(5949520, report.Total);
        Assert.Equal(["AED"], report.MissingRates);
        Assert.Equal(4, report.Lines.Count);
    }
}
