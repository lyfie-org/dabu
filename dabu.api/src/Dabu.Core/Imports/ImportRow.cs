namespace Dabu.Core.Imports;

public sealed record ImportRow(
    Guid Id,
    Guid BatchId,
    Guid HouseholdId,
    Guid AccountId,
    int LineNumber,
    IReadOnlyList<string> Cells,
    string? Fingerprint,
    DateOnly? BookedOn,
    long? MinorUnits,
    string Currency,
    string? Payee,
    string? Memo,
    string? Reference,
    ImportRowStatus Status,
    string? Problem,
    Guid? EntryId);
