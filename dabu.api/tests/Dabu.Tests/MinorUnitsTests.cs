using Dabu.Core.Money;

namespace Dabu.Tests;

public sealed class MinorUnitsTests
{
    [Theory]
    [InlineData("1234.50", "INR", 123450)]
    [InlineData("-0.05", "INR", -5)]
    [InlineData("7", "INR", 700)]
    [InlineData("1500", "JPY", 1500)]
    [InlineData("1.234", "KWD", 1234)]
    [InlineData("0.0001", "CLF", 1)]
    [InlineData("92233720368547758.07", "USD", long.MaxValue)]
    public void AmountsParseAtTheCurrencysExponent(string text, string code, long expected)
    {
        Assert.True(MinorUnits.TryParse(text, Currencies.Find(code), out var minorUnits));
        Assert.Equal(expected, minorUnits);
    }

    [Theory]
    [InlineData("1.234", "INR")]
    [InlineData("10.5", "JPY")]
    [InlineData("1,234.00", "INR")]
    [InlineData("1.", "INR")]
    [InlineData(".5", "INR")]
    [InlineData("", "INR")]
    [InlineData("--1", "INR")]
    [InlineData("1e3", "INR")]
    [InlineData("92233720368547758.08", "USD")]
    [InlineData(" 1", "INR")]
    public void MalformedOrTooPreciseAmountsAreRejected(string text, string code)
    {
        Assert.False(MinorUnits.TryParse(text, Currencies.Find(code), out _));
    }

    [Theory]
    [InlineData(123450, "INR", "1234.50")]
    [InlineData(-5, "INR", "-0.05")]
    [InlineData(0, "INR", "0.00")]
    [InlineData(1500, "JPY", "1500")]
    [InlineData(1234, "KWD", "1.234")]
    [InlineData(long.MinValue, "USD", "-92233720368547758.08")]
    public void AmountsFormatWithExactlyTheCurrencysDecimals(long minorUnits, string code, string expected)
    {
        Assert.Equal(expected, MinorUnits.Format(minorUnits, Currencies.Find(code)));
    }

    [Fact]
    public void EveryFormattedAmountParsesBackToItself()
    {
        var random = new Random(4217);
        foreach (var currency in Currencies.All)
        {
            for (var sample = 0; sample < 200; sample++)
            {
                var minorUnits = random.NextInt64(long.MinValue + 1, long.MaxValue);
                Assert.True(MinorUnits.TryParse(MinorUnits.Format(minorUnits, currency), currency, out var parsed));
                Assert.Equal(minorUnits, parsed);
            }
        }
    }

    [Fact]
    public void TheCurrencyTableKnowsTheUnusualExponents()
    {
        Assert.Equal(0, Currencies.Find("JPY").Exponent);
        Assert.Equal(3, Currencies.Find("BHD").Exponent);
        Assert.Equal(4, Currencies.Find("CLF").Exponent);
        Assert.False(Currencies.TryFind("XAU", out _));
    }
}
