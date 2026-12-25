using System.Globalization;
using System.Text;

namespace Dabu.Core.Imports;

public static class LocaleNumber
{
    private const int MaxDigits = 15;

    public static bool TryParse(string text, char decimalSeparator, out decimal number)
    {
        number = 0;
        var trimmed = text.Trim();
        var normalised = new StringBuilder(trimmed.Length);
        var digits = 0;
        foreach (var character in trimmed)
        {
            if (char.IsAsciiDigit(character))
            {
                digits++;
                normalised.Append(character);
            }
            else if (character == decimalSeparator)
            {
                normalised.Append('.');
            }
            else if (character is '-' or '+' && normalised.Length == 0)
            {
                normalised.Append(character);
            }
            else if (character is not (',' or '.' or ' ' or '\''))
            {
                return false;
            }
        }

        return digits is > 0 and <= MaxDigits
            && decimal.TryParse(normalised.ToString(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out number);
    }
}
