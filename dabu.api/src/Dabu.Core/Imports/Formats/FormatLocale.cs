namespace Dabu.Core.Imports.Formats;

public sealed record FormatLocale(DateOrder DateOrder, string DecimalSeparator)
{
    public bool DecimalComma => DecimalSeparator == ",";
}
