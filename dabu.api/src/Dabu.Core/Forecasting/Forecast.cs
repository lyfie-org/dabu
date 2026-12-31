using Dabu.Core.Money;
using Dabu.Core.Recurring;

namespace Dabu.Core.Forecasting;

public sealed record ForecastPoint(DateOnly On, long Low, long Expected, long High);

public sealed record ExpectedPayment(Bill Bill, long Low, long High);

public sealed record EverydaySpending(long Low, long Typical, long High, int Windows);

public sealed record ForecastReport(
    string Currency,
    long Start,
    IReadOnlyList<ForecastPoint> Points,
    IReadOnlyList<ExpectedPayment> Payments,
    EverydaySpending? Everyday,
    IReadOnlyList<string> MissingRates)
{
    public ForecastPoint Lowest => Points.MinBy(point => point.Expected)!;
}

public static class Forecast
{
    public const int WindowDays = 30;
    public const int LongestHistory = 3;

    public static EverydaySpending? Everyday(IReadOnlyList<long> windows) =>
        windows.Count == 0 ? null : new EverydaySpending(windows.Min(), (long)windows.Average(), windows.Max(), windows.Count);

    public static ForecastReport Project(
        IEnumerable<(string Currency, long MinorUnits)> balances,
        IEnumerable<Bill> bills,
        EverydaySpending? everyday,
        RateBook rates,
        string currency,
        DateOnly today,
        int days)
    {
        var missing = new SortedSet<string>(StringComparer.Ordinal);
        var start = balances.Sum(balance => InCurrency(balance.MinorUnits, balance.Currency));
        var payments = bills
            .Where(bill => bill.Status is BillStatus.Due or BillStatus.Upcoming)
            .OrderBy(bill => bill.DueOn)
            .ThenBy(bill => bill.Item.Name, StringComparer.OrdinalIgnoreCase)
            .Select(Expected)
            .ToList();
        var paymentsByDay = payments
            .GroupBy(payment => payment.Bill.DueOn > today ? payment.Bill.DueOn : today.AddDays(1))
            .ToDictionary(
                day => day.Key,
                day => (
                    Low: day.Sum(payment => InCurrency(payment.Low, payment.Bill.Item.Currency)),
                    Expected: day.Sum(payment => InCurrency(payment.Bill.Item.Amount, payment.Bill.Item.Currency)),
                    High: day.Sum(payment => InCurrency(payment.High, payment.Bill.Item.Currency))));

        var points = new List<ForecastPoint> { new(today, start, start, start) };
        var (low, expected, high) = (start, start, start);
        for (var day = 1; day <= days; day++)
        {
            var on = today.AddDays(day);
            if (paymentsByDay.TryGetValue(on, out var due))
            {
                low += due.Low;
                expected += due.Expected;
                high += due.High;
            }

            points.Add(new ForecastPoint(
                on,
                low - Share(everyday?.High, day),
                expected - Share(everyday?.Typical, day),
                high - Share(everyday?.Low, day)));
        }

        return new ForecastReport(currency, start, points, payments, everyday, missing.ToList());

        long InCurrency(long minorUnits, string from)
        {
            if (rates.Convert(minorUnits, from, currency, today) is { } conversion)
            {
                return conversion.MinorUnits;
            }

            missing.Add(from);
            return 0;
        }
    }

    private static ExpectedPayment Expected(Bill bill)
    {
        var margin = Math.Abs(bill.Item.Amount) * bill.Item.TolerancePercent / 100;
        return new ExpectedPayment(bill, bill.Item.Amount - margin, bill.Item.Amount + margin);
    }

    private static long Share(long? window, int day) => (long)((decimal)(window ?? 0) * day / WindowDays);
}
