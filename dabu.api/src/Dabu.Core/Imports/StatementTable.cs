using Dabu.Core.Imports.Formats;
using Dabu.Core.Money;

namespace Dabu.Core.Imports;

public sealed class StatementTable(FileFormat format, IReadOnlyList<string[]> rows, FormatSpec? spec = null, int headerIndex = 0, int firstColumn = 0)
    : StatementFile(format, spec)
{
    public const int MaxBytes = 20 * 1024 * 1024;
    public const int MaxRows = 50_000;
    public const int MaxColumns = 100;

    public override IReadOnlyList<string[]> Rows => rows;

    public override IReadOnlyList<string> Header => Mapping is null ? [] : HeaderFor(Mapping);

    public override string? Currency => null;

    public int ColumnCount => rows.Count == 0 ? 0 : rows.Max(row => row.Length);

    public ColumnMapping? Mapping { get; } = spec?.Table?.MappingAt(headerIndex, firstColumn, spec.Locale!);

    public IReadOnlyList<string> HeaderFor(ColumnMapping mapping) =>
        mapping.HeaderRows > 0 && mapping.HeaderRows <= rows.Count ? rows[mapping.HeaderRows - 1] : [];

    public override IReadOnlyList<StatementLine> Lines(Currency currency)
    {
        if (Mapping is null)
        {
            throw new InvalidOperationException("Only a table in a known layout can be read without a column mapping.");
        }

        var end = Mapping.HeaderRows;
        while (end < rows.Count && !Spec!.Table!.Ends(rows[end]))
        {
            end++;
        }

        return MappedStatement.Read(rows.Take(end).ToList(), Mapping, currency);
    }

    public IReadOnlyList<StatementLine> Lines(ColumnMapping mapping, Currency currency) => MappedStatement.Read(rows, mapping, currency);

    public override StatementPeriod? Period(IReadOnlyList<StatementLine> lines, Currency currency) => StatementPeriod.FromRunningBalances(lines);
}
