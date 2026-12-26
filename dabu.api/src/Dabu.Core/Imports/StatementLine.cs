namespace Dabu.Core.Imports;

public sealed record StatementLine(
    int LineNumber,
    IReadOnlyList<string> Cells,
    DateOnly? BookedOn,
    long? MinorUnits,
    string? Payee,
    string? Memo,
    string? Reference,
    string? Problem,
    long? Balance);
