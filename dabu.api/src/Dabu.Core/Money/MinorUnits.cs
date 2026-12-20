using System.Globalization;

namespace Dabu.Core.Money;

public static class MinorUnits
{
    public static bool TryParse(string text, Currency currency, out long minorUnits)
    {
        minorUnits = 0;
        var negative = text.StartsWith('-');
        var digits = negative ? text[1..] : text;
        var parts = digits.Split('.');
        if (parts.Length > 2 || parts[0].Length == 0 || !parts.All(part => part.All(char.IsAsciiDigit)))
        {
            return false;
        }

        var fraction = parts.Length == 2 ? parts[1] : "";
        if (fraction.Length > currency.Exponent || (parts.Length == 2 && fraction.Length == 0))
        {
            return false;
        }

        var scaled = parts[0] + fraction.PadRight(currency.Exponent, '0');
        if (!long.TryParse(scaled, NumberStyles.None, CultureInfo.InvariantCulture, out var magnitude))
        {
            return false;
        }

        minorUnits = negative ? -magnitude : magnitude;
        return true;
    }

    public static string Format(long minorUnits, Currency currency)
    {
        var magnitude = minorUnits < 0 ? -(decimal)minorUnits : minorUnits;
        var digits = magnitude.ToString(CultureInfo.InvariantCulture).PadLeft(currency.Exponent + 1, '0');
        var sign = minorUnits < 0 ? "-" : "";
        return currency.Exponent == 0
            ? sign + digits
            : $"{sign}{digits[..^currency.Exponent]}.{digits[^currency.Exponent..]}";
    }
}
