using System.Text.Json;
using Dabu.Core.Imports;

namespace Dabu.Data.Imports;

internal static class ImportRows
{
    public const string SelectRow =
        """
        select id, batch_id, household_id, account_id, line_number, cells, fingerprint, booked_on, minor_units, currency,
            payee, memo, reference, status, problem, entry_id
        from import_row
        """;

    public const string SelectBatch =
        """
        select import_batch.id, import_batch.household_id, import_batch.account_id, import_batch.file_sha256, import_batch.file_name,
            import_batch.parser, import_batch.mapping, import_batch.header, import_batch.profile_name, import_batch.created_by,
            import_batch.created_at, import_batch.rows_read, import_batch.rows_added, import_batch.rows_duplicate,
            import_batch.rows_unreadable,
            import_batch.source, import_batch.rows_from_alerts,
            (select count(*) from import_row where import_row.batch_id = import_batch.id and import_row.status = 'pending') as rows_pending
        from import_batch
        """;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string ToJson<T>(T value) => JsonSerializer.Serialize(value, Json);

    public static T FromJson<T>(string json) => JsonSerializer.Deserialize<T>(json, Json)!;

    public static string StatusColumn(ImportRowStatus status) => status.ToString().ToLowerInvariant();

    public sealed record RowRecord(
        Guid Id,
        Guid BatchId,
        Guid HouseholdId,
        Guid AccountId,
        int LineNumber,
        string Cells,
        string? Fingerprint,
        DateOnly? BookedOn,
        long? MinorUnits,
        string Currency,
        string? Payee,
        string? Memo,
        string? Reference,
        string Status,
        string? Problem,
        Guid? EntryId)
    {
        public ImportRow ToRow() =>
            new(
                Id,
                BatchId,
                HouseholdId,
                AccountId,
                LineNumber,
                FromJson<string[]>(Cells),
                Fingerprint,
                BookedOn,
                MinorUnits,
                Currency,
                Payee,
                Memo,
                Reference,
                Enum.Parse<ImportRowStatus>(Status, ignoreCase: true),
                Problem,
                EntryId);
    }

    public sealed record BatchRecord(
        Guid Id,
        Guid HouseholdId,
        Guid AccountId,
        string FileSha256,
        string FileName,
        string Parser,
        string? Mapping,
        string Header,
        string? ProfileName,
        Guid CreatedBy,
        DateTimeOffset CreatedAt,
        int RowsRead,
        int RowsAdded,
        int RowsDuplicate,
        int RowsUnreadable,
        string Source,
        int RowsFromAlerts,
        int RowsPending)
    {
        public ImportBatch ToBatch() =>
            new(
                Id,
                HouseholdId,
                AccountId,
                FileSha256,
                FileName,
                Parser,
                Mapping is null ? null : FromJson<ColumnMapping>(Mapping),
                FromJson<string[]>(Header),
                ProfileName,
                CreatedBy,
                CreatedAt,
                RowsRead,
                RowsAdded,
                RowsDuplicate,
                RowsUnreadable,
                RowsPending,
                Enum.Parse<BatchSource>(Source, ignoreCase: true),
                RowsFromAlerts);
    }
}
