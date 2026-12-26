using System.Globalization;
using Dabu.Core.Imports.Formats;
using Dabu.Core.Money;

namespace Dabu.Core.Imports;

public sealed class TransactionStatement(
    FileFormat format,
    FormatSpec spec,
    string? currency,
    IReadOnlyList<string> header,
    IReadOnlyList<TransactionRecord> records,
    ReportedBalances balances)
    : StatementFile(format, spec)
{
    public override IReadOnlyList<string[]> Rows { get; } = [[.. header], .. records.Select(record => record.Cells.ToArray())];

    public override IReadOnlyList<string> Header => header;

    public override string? Currency => currency;

    public IReadOnlyList<TransactionRecord> Records => records;

    public override IReadOnlyList<StatementLine> Lines(Currency currency) => records.Select(record => ToLine(record, currency)).ToList();

    public override StatementPeriod? Period(IReadOnlyList<StatementLine> lines, Currency currency)
    {
        if (balances.Closing is not { } closing || balances.To is not { } to || ToMinorUnits(closing, currency) is not { } closingMinorUnits)
        {
            return null;
        }

        var opening = balances.Opening is { } amount ? ToMinorUnits(amount, currency) : null;
        return new StatementPeriod(balances.From, to, opening, closingMinorUnits);
    }

    private static StatementLine ToLine(TransactionRecord record, Currency currency)
    {
        var problem = record.Problem;
        long? minorUnits = null;
        if (problem is null && record.Amount is { } amount)
        {
            minorUnits = ToMinorUnits(amount, currency);
            if (minorUnits is null)
            {
                problem = $"{amount.ToString(CultureInfo.InvariantCulture)} has more decimal places than {currency.Code} allows.";
            }
            else if (minorUnits == 0)
            {
                problem = "The amount is zero, so there is nothing to record.";
                minorUnits = null;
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
            problem,
            null);
    }

    private static long? ToMinorUnits(decimal amount, Currency currency)
    {
        var scaled = amount * Pow10(currency.Exponent);
        return scaled == decimal.Truncate(scaled) ? (long)scaled : null;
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
