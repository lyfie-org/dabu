using System.Text.RegularExpressions;
using Dabu.Core.Money;

namespace Dabu.Core.Imports;

public static partial class MappedStatement
{
    public const string Parser = "mapped-table/1";

    public static IReadOnlyList<StatementLine> Read(IReadOnlyList<string[]> rows, ColumnMapping mapping, Currency currency)
    {
        var lines = new List<StatementLine>();
        for (var index = mapping.HeaderRows; index < rows.Count; index++)
        {
            if (ReadLine(index + 1, rows[index], mapping, currency) is { } line)
            {
                lines.Add(line);
            }
        }

        return lines;
    }

    public static string? Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return Whitespace().Replace(text.Trim(), " ");
    }

    public static string? CleanReference(string? text) =>
        Clean(text) is { } reference && reference.Any(character => char.IsLetter(character) || character is >= '1' and <= '9') ? reference : null;

    private static StatementLine? ReadLine(int lineNumber, string[] cells, ColumnMapping mapping, Currency currency)
    {
        var dateText = Cell(cells, mapping.DateColumn);
        var hasDate = DateText.TryParse(dateText, mapping.DateOrder, out var bookedOn);
        var amount = ReadAmount(cells, mapping, currency);
        if (!hasDate && amount.MinorUnits is null)
        {
            return null;
        }

        string? problem = null;
        if (!hasDate)
        {
            problem = dateText.Length == 0 ? "The date is missing." : $"\"{dateText}\" is not a date in {Describe(mapping.DateOrder)} order.";
        }
        else if (amount.Problem is not null)
        {
            problem = amount.Problem;
        }
        else if (amount.MinorUnits == 0)
        {
            problem = "The amount is zero, so there is nothing to record.";
        }

        var minorUnits = amount.MinorUnits is { } value && mapping.NegateAmounts ? -value : amount.MinorUnits;
        var balance = ReadBalance(cells, mapping, currency);
        return new StatementLine(
            lineNumber,
            cells,
            hasDate ? bookedOn : null,
            problem is null ? minorUnits : null,
            Clean(Cell(cells, mapping.PayeeColumn)),
            mapping.MemoColumn is { } memo ? Clean(Cell(cells, memo)) : null,
            mapping.ReferenceColumn is { } reference ? CleanReference(Cell(cells, reference)) : null,
            problem,
            problem is null ? balance : null);
    }

    private static (long? MinorUnits, string? Problem) ReadAmount(string[] cells, ColumnMapping mapping, Currency currency)
    {
        if (mapping.AmountColumn is { } amountColumn)
        {
            var text = Cell(cells, amountColumn);
            if (text.Length == 0)
            {
                return (null, "The amount is missing.");
            }

            if (!AmountText.TryParse(text, mapping.DecimalComma, currency, out var signed))
            {
                return (null, $"\"{text}\" is not a {currency.Code} amount.");
            }

            return mapping.DirectionColumn is { } directionColumn ? WithDirection(Math.Abs(signed), Cell(cells, directionColumn)) : (signed, null);
        }

        var debitText = mapping.DebitColumn is { } debitColumn ? Cell(cells, debitColumn) : "";
        var creditText = mapping.CreditColumn is { } creditColumn ? Cell(cells, creditColumn) : "";
        long? debit = null;
        long? credit = null;
        if (debitText.Length > 0)
        {
            if (!AmountText.TryParse(debitText, mapping.DecimalComma, currency, out var parsed))
            {
                return (null, $"\"{debitText}\" is not a {currency.Code} amount.");
            }

            debit = parsed == 0 ? null : -Math.Abs(parsed);
        }

        if (creditText.Length > 0)
        {
            if (!AmountText.TryParse(creditText, mapping.DecimalComma, currency, out var parsed))
            {
                return (null, $"\"{creditText}\" is not a {currency.Code} amount.");
            }

            credit = parsed == 0 ? null : Math.Abs(parsed);
        }

        return (debit, credit) switch
        {
            (null, null) when debitText.Length > 0 || creditText.Length > 0 => (0, null),
            (null, null) => (null, "The amount is missing."),
            ({ }, { }) => (null, "Both money out and money in have an amount."),
            _ => (debit ?? credit, null),
        };
    }

    private static long? ReadBalance(string[] cells, ColumnMapping mapping, Currency currency)
    {
        if (mapping.BalanceColumn is not { } column || !AmountText.TryParse(Cell(cells, column), mapping.DecimalComma, currency, out var balance))
        {
            return null;
        }

        return mapping.NegateAmounts ? -balance : balance;
    }

    private static (long? MinorUnits, string? Problem) WithDirection(long magnitude, string direction)
    {
        if (direction.Length == 0)
        {
            return (null, "The column that says Dr or Cr is empty.");
        }

        return direction.ToLowerInvariant().TrimEnd('.') switch
        {
            "dr" or "d" or "db" or "debit" or "withdrawal" => (-magnitude, null),
            "cr" or "c" or "credit" or "deposit" => (magnitude, null),
            _ => (null, $"\"{direction}\" does not say whether money went out (Dr) or came in (Cr)."),
        };
    }

    private static string Cell(string[] cells, int column) => column < cells.Length ? cells[column].Trim() : "";

    private static string Describe(DateOrder order) => order switch
    {
        DateOrder.MonthDayYear => "month-day-year",
        DateOrder.YearMonthDay => "year-month-day",
        _ => "day-month-year",
    };

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
