using System.Globalization;

namespace Dabu.Core.Money;

public static class FixedPoint
{
    public const int RateScale = 10;
    public const int QuantityScale = 8;

    public static bool TryParse(string text, int scale, out long scaled)
    {
        scaled = 0;
        var parts = text.Split('.');
        if (parts.Length > 2 || parts[0].Length == 0 || !parts.All(part => part.All(char.IsAsciiDigit)))
        {
            return false;
        }

        var fraction = parts.Length == 2 ? parts[1] : "";
        if (fraction.Length > scale || (parts.Length == 2 && fraction.Length == 0))
        {
            return false;
        }

        return long.TryParse(parts[0] + fraction.PadRight(scale, '0'), NumberStyles.None, CultureInfo.InvariantCulture, out scaled);
    }

    public static decimal ToDecimal(long scaled, int scale) => scaled / Pow10(scale);

    public static long FromDecimal(decimal value, int scale) => (long)decimal.Round(value * Pow10(scale), MidpointRounding.ToEven);

    public static string Format(long scaled, int scale) =>
        ToDecimal(scaled, scale).ToString("0.##########", CultureInfo.InvariantCulture);

    public static decimal Pow10(int exponent)
    {
        var value = 1m;
        for (var step = 0; step < exponent; step++)
        {
            value *= 10;
        }

        return value;
    }
}
