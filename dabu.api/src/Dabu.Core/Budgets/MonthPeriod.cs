namespace Dabu.Core.Budgets;

public readonly record struct MonthPeriod(int Year, int Month, int StartDay)
{
    public DateOnly Start => new(Year, Month, StartDay);

    public DateOnly End => Start.AddMonths(1).AddDays(-1);

    public int Key => (Year * 100) + Month;

    public static MonthPeriod FromKey(int key, int startDay) => new(key / 100, key % 100, startDay);

    public static MonthPeriod Containing(DateOnly day, int startDay)
    {
        var start = day.Day >= startDay ? day : day.AddMonths(-1);
        return new MonthPeriod(start.Year, start.Month, startDay);
    }

    public MonthPeriod Add(int months)
    {
        var start = Start.AddMonths(months);
        return this with { Year = start.Year, Month = start.Month };
    }

    public IReadOnlyList<MonthPeriod> FinancialYear(int startMonth)
    {
        var first = this with { Year = Month >= startMonth ? Year : Year - 1, Month = startMonth };
        return Enumerable.Range(0, 12).Select(first.Add).ToList();
    }
}
