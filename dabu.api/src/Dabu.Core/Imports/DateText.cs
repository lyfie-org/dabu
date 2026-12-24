using System.Globalization;

namespace Dabu.Core.Imports;

public static class DateText
{
    private static readonly char[] Separators = ['/', '-', '.', ' ', ','];

    public static bool TryParse(string text, DateOrder order, out DateOnly date)
    {
        var trimmed = WithoutTime(text.Trim());
        if (DateOnly.TryParseExact(trimmed, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
        {
            return true;
        }

        var parts = trimmed.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 3)
        {
            return false;
        }

        var namedMonth = Array.FindIndex(parts, part => MonthNumber(part) is not null);
        var (day, month, year) = namedMonth switch
        {
            0 => (parts[1], parts[0], parts[2]),
            1 => (parts[0], parts[1], parts[2]),
            _ when parts[0].Length == 4 || order == DateOrder.YearMonthDay => (parts[2], parts[1], parts[0]),
            _ when order == DateOrder.MonthDayYear => (parts[1], parts[0], parts[2]),
            _ => (parts[0], parts[1], parts[2]),
        };

        if (!TryNumber(day, out var dayNumber) || !TryMonth(month, out var monthNumber) || !TryYear(year, out var yearNumber))
        {
            return false;
        }

        return TryDate(yearNumber, monthNumber, dayNumber, out date);
    }

    private static string WithoutTime(string text)
    {
        var timeStart = text.IndexOfAny(['T', ' ']);
        if (timeStart > 0 && text[..timeStart].IndexOfAny(['/', '-', '.']) >= 0 && text[(timeStart + 1)..].Contains(':'))
        {
            return text[..timeStart];
        }

        return text;
    }

    private static int? MonthNumber(string text)
    {
        var names = CultureInfo.InvariantCulture.DateTimeFormat;
        for (var month = 1; month <= 12; month++)
        {
            if (text.Equals(names.GetMonthName(month), StringComparison.OrdinalIgnoreCase)
                || text.Equals(names.GetAbbreviatedMonthName(month), StringComparison.OrdinalIgnoreCase))
            {
                return month;
            }
        }

        return text.Equals("sept", StringComparison.OrdinalIgnoreCase) ? 9 : null;
    }

    private static bool TryMonth(string text, out int month)
    {
        if (MonthNumber(text) is { } named)
        {
            month = named;
            return true;
        }

        return TryNumber(text, out month);
    }

    private static bool TryNumber(string text, out int number)
    {
        number = 0;
        return text.Length is > 0 and <= 2 && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number);
    }

    private static bool TryYear(string text, out int year)
    {
        year = 0;
        if (text.Length is not (2 or 4) || !int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
        {
            return false;
        }

        year = text.Length == 2 ? 2000 + parsed : parsed;
        return true;
    }

    private static bool TryDate(int year, int month, int day, out DateOnly date)
    {
        date = default;
        if (year is < 1900 or > 2199 || month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
        {
            return false;
        }

        date = new DateOnly(year, month, day);
        return true;
    }
}
