namespace Dabu.Core.Imports;

public sealed record ColumnMapping(
    int HeaderRows,
    int DateColumn,
    DateOrder DateOrder,
    int? AmountColumn,
    int? DebitColumn,
    int? CreditColumn,
    bool NegateAmounts,
    bool DecimalComma,
    int PayeeColumn,
    int? MemoColumn,
    int? ReferenceColumn,
    int? DirectionColumn = null,
    int? BalanceColumn = null)
{
    public string? Problem(int columnCount)
    {
        if (HeaderRows is < 0 or > 100)
        {
            return "Skip between 0 and 100 rows at the top.";
        }

        if (AmountColumn is null && DebitColumn is null && CreditColumn is null)
        {
            return "Pick the amount column, or the columns for money out and money in.";
        }

        if (AmountColumn is not null && (DebitColumn is not null || CreditColumn is not null))
        {
            return "Use one amount column, or separate columns for money out and money in, not both.";
        }

        if (DirectionColumn is not null && AmountColumn is null)
        {
            return "A column that says Dr or Cr goes with a single amount column.";
        }

        int?[] columns = [DateColumn, AmountColumn, DebitColumn, CreditColumn, PayeeColumn, MemoColumn, ReferenceColumn, DirectionColumn, BalanceColumn];
        if (columns.Any(column => column is { } index && (index < 0 || index >= columnCount)))
        {
            return "One of the chosen columns is not in the file.";
        }

        var used = columns.OfType<int>().ToList();
        return used.Distinct().Count() == used.Count ? null : "Each column can have only one meaning.";
    }
}
