namespace Dabu.Core.Imports.Formats;

public sealed record TableLayout(IReadOnlyList<string> Header, TableColumns Columns, bool SpendingIsPositive = false, string? EndsBefore = null)
{
    public ColumnMapping MappingAt(int headerIndex, int firstColumn, FormatLocale locale)
    {
        return new ColumnMapping(
            headerIndex + 1,
            firstColumn + IndexOf(Columns.Date)!.Value,
            locale.DateOrder,
            firstColumn + Optional(Columns.Amount),
            firstColumn + Optional(Columns.Debit),
            firstColumn + Optional(Columns.Credit),
            SpendingIsPositive,
            locale.DecimalComma,
            firstColumn + IndexOf(Columns.Payee)!.Value,
            firstColumn + Optional(Columns.Memo),
            firstColumn + Optional(Columns.Reference),
            firstColumn + Optional(Columns.Direction),
            firstColumn + Optional(Columns.Balance));
    }

    public int? FirstColumnOfHeader(string[] cells)
    {
        var first = 0;
        while (first < cells.Length && string.IsNullOrWhiteSpace(cells[first]))
        {
            first++;
        }

        var end = cells.Length;
        while (end > first && string.IsNullOrWhiteSpace(cells[end - 1]))
        {
            end--;
        }

        if (end - first != Header.Count)
        {
            return null;
        }

        for (var column = 0; column < Header.Count; column++)
        {
            if (!SameName(cells[first + column], Header[column]))
            {
                return null;
            }
        }

        return first;
    }

    public bool Ends(string[] cells) =>
        EndsBefore is not null
        && string.Join(" ", cells.Where(cell => !string.IsNullOrWhiteSpace(cell)).Select(cell => cell.Trim()))
            .StartsWith(EndsBefore, StringComparison.OrdinalIgnoreCase);

    public int? IndexOf(string name)
    {
        for (var column = 0; column < Header.Count; column++)
        {
            if (SameName(Header[column], name))
            {
                return column;
            }
        }

        return null;
    }

    private int? Optional(string? name) => name is null ? null : IndexOf(name);

    private static bool SameName(string cell, string name) =>
        string.Equals(MappedStatement.Clean(cell), MappedStatement.Clean(name), StringComparison.OrdinalIgnoreCase);
}
