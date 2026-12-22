namespace Dabu.Core.Money;

public sealed class RateBook(IEnumerable<ExchangeRate> rates)
{
    private readonly List<ExchangeRate> rates = rates.ToList();

    public Conversion? Convert(long minorUnits, string from, string to, DateOnly on)
    {
        if (from == to)
        {
            return new Conversion(minorUnits, null);
        }

        var rate = Find(from, to, on);
        if (rate is null)
        {
            return null;
        }

        var source = Currencies.Find(from);
        var target = Currencies.Find(to);
        var major = minorUnits / FixedPoint.Pow10(source.Exponent);
        var converted = decimal.Round(major * rate.Rate * FixedPoint.Pow10(target.Exponent), MidpointRounding.ToEven);
        return new Conversion((long)converted, rate);
    }

    public ExchangeRate? Find(string from, string to, DateOnly on) =>
        Candidates(from, to, on)
            .OrderByDescending(rate => rate.On)
            .ThenByDescending(rate => rate.Source == RateSource.Manual)
            .FirstOrDefault();

    private IEnumerable<ExchangeRate> Candidates(string from, string to, DateOnly on)
    {
        var known = rates.Where(rate => rate.On <= on).ToList();

        var direct = Latest(known, from, to);
        if (direct is not null)
        {
            yield return direct;
        }

        var inverse = Latest(known, to, from);
        if (inverse is not null)
        {
            yield return inverse with { Base = from, Quote = to, Rate = 1m / inverse.Rate };
        }

        foreach (var hub in known.Where(rate => rate.Source == RateSource.Fetched).Select(rate => rate.Base).Distinct())
        {
            var toFrom = Latest(known, hub, from, RateSource.Fetched);
            var toTo = Latest(known, hub, to, RateSource.Fetched);
            if (toFrom is not null && toTo is not null)
            {
                var older = toFrom.On < toTo.On ? toFrom.On : toTo.On;
                yield return new ExchangeRate(from, to, older, toTo.Rate / toFrom.Rate, RateSource.Fetched);
            }
        }
    }

    private static ExchangeRate? Latest(List<ExchangeRate> known, string from, string to, RateSource? source = null) =>
        known
            .Where(rate => rate.Base == from && rate.Quote == to && (source is null || rate.Source == source))
            .OrderByDescending(rate => rate.On)
            .ThenByDescending(rate => rate.Source == RateSource.Manual)
            .FirstOrDefault();
}
