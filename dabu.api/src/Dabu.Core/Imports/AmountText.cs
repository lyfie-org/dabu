using System.Globalization;
using System.Text;
using Dabu.Core.Money;

namespace Dabu.Core.Imports;

public static class AmountText
{
    public static bool TryParse(string text, bool decimalComma, Currency currency, out long minorUnits)
    {
        minorUnits = 0;
        var trimmed = text.Trim();
        var negative = false;
        if (trimmed.EndsWith("dr", StringComparison.OrdinalIgnoreCase))
        {
            negative = true;
            trimmed = trimmed[..^2];
        }
        else if (trimmed.EndsWith("cr", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[..^2];
        }

        trimmed = trimmed.Trim().TrimEnd('.');
        if (trimmed.StartsWith('(') && trimmed.EndsWith(')'))
        {
            negative = !negative;
            trimmed = trimmed[1..^1];
        }

        var digits = new StringBuilder(trimmed.Length);
        foreach (var character in trimmed)
        {
            if (character == '-' || character == '\u2212')
            {
                negative = !negative;
            }
            else if (character == '+' || char.IsWhiteSpace(character) || character == '\'' || char.IsLetter(character)
                || CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.CurrencySymbol)
            {
                continue;
            }
            else if (character == (decimalComma ? '.' : ','))
            {
                continue;
            }
            else if (character == (decimalComma ? ',' : '.'))
            {
                digits.Append('.');
            }
            else if (char.IsAsciiDigit(character))
            {
                digits.Append(character);
            }
            else
            {
                return false;
            }
        }

        var number = TrimSurplusZeros(digits.ToString(), currency.Exponent);
        if (!MinorUnits.TryParse(number, currency, out var magnitude))
        {
            return false;
        }

        minorUnits = negative ? -magnitude : magnitude;
        return true;
    }

    private static string TrimSurplusZeros(string number, int exponent)
    {
        var point = number.IndexOf('.');
        if (point < 0)
        {
            return number;
        }

        var keep = point + 1 + exponent;
        var trimmed = number.Length > keep && number[keep..].All(digit => digit == '0') ? number[..keep] : number;
        return trimmed.EndsWith('.') ? trimmed[..^1] : trimmed;
    }
}
