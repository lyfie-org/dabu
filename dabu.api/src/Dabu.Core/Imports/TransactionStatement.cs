using System.Globalization;
using Dabu.Core.Imports.Formats;
using Dabu.Core.Money;

namespace Dabu.Core.Imports;

public sealed class TransactionStatement(
    FileFormat format,
    FormatSpec spec,
    string? currency,
    IReadOnlyList<string> header,
    IReadOnlyList<TransactionRecord> records)
    : StatementFile(format, spec)
{
    public override IReadOnlyList<string[]> Rows { get; } = [[.. header], .. records.Select(record => record.Cells.ToArray())];

    public override IReadOnlyList<string> Header => header;

    public override string? Currency => currency;

    public IReadOnlyList<TransactionRecord> Records => records;

    public override IReadOnlyList<StatementLine> Lines(Currency currency) => records.Select(record => ToLine(record, currency)).ToList();

    private static StatementLine ToLine(TransactionRecord record, Currency currency)
    {
        var problem = record.Problem;
        long? minorUnits = null;
        if (problem is null && record.Amount is { } amount)
        {
            var scaled = amount * Pow10(currency.Exponent);
            if (scaled != decimal.Truncate(scaled))
            {
                problem = $"{amount.ToString(CultureInfo.InvariantCulture)} has more decimal places than {currency.Code} allows.";
            }
            else if (scaled == 0)
            {
                problem = "The amount is zero, so there is nothing to record.";
            }
            else
            {
                minorUnits = (long)scaled;
            }
        }

        return new StatementLine(
            record.LineNumber,
            record.Cells,
            record.BookedOn,
            problem is null ? minorUnits : null,
            MappedStatement.Clean(record.Payee),
            MappedStatement.Clean(record.Memo),
            MappedStatement.CleanReference(record.Reference),
            problem);
    }

    private static decimal Pow10(int exponent)
    {
        var factor = 1m;
        for (var step = 0; step < exponent; step++)
        {
            factor *= 10;
        }

        return factor;
    }
}
