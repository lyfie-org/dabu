using Dabu.Core.Imports.Formats;
using Dabu.Core.Money;

namespace Dabu.Core.Imports;

public abstract class StatementFile(FileFormat format, FormatSpec? spec)
{
    public FileFormat Format => format;

    public FormatSpec? Spec => spec;

    public abstract IReadOnlyList<string[]> Rows { get; }

    public abstract IReadOnlyList<string> Header { get; }

    public abstract string? Currency { get; }

    public abstract IReadOnlyList<StatementLine> Lines(Currency currency);

    public abstract StatementPeriod? Period(IReadOnlyList<StatementLine> lines, Currency currency);
}
