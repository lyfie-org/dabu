namespace Dabu.Core.Imports;

public sealed record ImportBatch(
    Guid Id,
    Guid HouseholdId,
    Guid AccountId,
    string FileSha256,
    string FileName,
    string Parser,
    ColumnMapping? Mapping,
    IReadOnlyList<string> Header,
    string? ProfileName,
    Guid CreatedBy,
    DateTimeOffset CreatedAt,
    int RowsRead,
    int RowsAdded,
    int RowsDuplicate,
    int RowsUnreadable,
    int RowsPending,
    BatchSource Source = BatchSource.File,
    int RowsFromAlerts = 0);
