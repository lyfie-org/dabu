namespace Dabu.Core.Imports;

public sealed record TransactionRecord(
    int LineNumber,
    IReadOnlyList<string> Cells,
    DateOnly? BookedOn,
    decimal? Amount,
    string? Payee,
    string? Memo,
    string? Reference,
    string? Problem);
