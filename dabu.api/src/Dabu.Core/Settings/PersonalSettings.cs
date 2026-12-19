namespace Dabu.Core.Settings;

public sealed record PersonalSettings(
    string? Locale,
    string? BaseCurrency,
    string? DateFormat,
    int? WeekStart,
    int MonthStartDay,
    int FinancialYearStartMonth)
{
    public static PersonalSettings Defaults { get; } = new(null, null, null, null, 1, 1);
}
