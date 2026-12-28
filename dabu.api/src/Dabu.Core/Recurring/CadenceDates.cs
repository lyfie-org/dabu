namespace Dabu.Core.Recurring;

public static class CadenceDates
{
    public static DateOnly Nth(this Cadence cadence, DateOnly first, int occurrence) => cadence switch
    {
        Cadence.Weekly => first.AddDays(7 * occurrence),
        Cadence.Monthly => first.AddMonths(occurrence),
        Cadence.Quarterly => first.AddMonths(3 * occurrence),
        _ => first.AddYears(occurrence),
    };

    public static int Days(this Cadence cadence) => cadence switch
    {
        Cadence.Weekly => 7,
        Cadence.Monthly => 30,
        Cadence.Quarterly => 91,
        _ => 365,
    };

    public static int Window(this Cadence cadence) => cadence switch
    {
        Cadence.Weekly => 2,
        Cadence.Monthly => 5,
        Cadence.Quarterly => 7,
        _ => 10,
    };

    public static Cadence? FromInterval(double days) => days switch
    {
        >= 6 and <= 8 => Cadence.Weekly,
        >= 26 and <= 35 => Cadence.Monthly,
        >= 84 and <= 98 => Cadence.Quarterly,
        >= 350 and <= 380 => Cadence.Yearly,
        _ => null,
    };
}
