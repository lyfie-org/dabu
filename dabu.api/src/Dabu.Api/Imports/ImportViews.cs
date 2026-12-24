using Dabu.Api.Ledger;
using Dabu.Core.Imports;

namespace Dabu.Api.Imports;

public sealed record FileView(string Sha256, string Name, string Format, int RowCount, int ColumnCount, IReadOnlyList<string[]> Rows, ColumnMapping? Guess);

public sealed record BatchView(
    Guid Id,
    Guid AccountId,
    string FileName,
    string Sha256,
    DateTimeOffset CreatedAt,
    string? ProfileName,
    ColumnMapping Mapping,
    IReadOnlyList<string> Header,
    int Read,
    int Added,
    int Duplicates,
    int Unreadable,
    int Pending)
{
    public static BatchView From(ImportBatch batch) =>
        new(
            batch.Id,
            batch.AccountId,
            batch.FileName,
            batch.FileSha256,
            batch.CreatedAt,
            batch.ProfileName,
            batch.Mapping,
            batch.Header,
            batch.RowsRead,
            batch.RowsAdded,
            batch.RowsDuplicate,
            batch.RowsUnreadable,
            batch.RowsPending);
}

public sealed record BatchDetail(BatchView Batch, IReadOnlyList<UnreadableLine> Problems);

public sealed record UnreadableLine(int LineNumber, IReadOnlyList<string> Cells, string Problem);

public sealed record ProfileView(Guid Id, string Name, ColumnMapping Mapping)
{
    public static ProfileView From(ImportProfile profile) => new(profile.Id, profile.Name, profile.Mapping);
}

public sealed record ReviewPage(int Waiting, IReadOnlyList<ReviewRow> Rows);

public sealed record ReviewRow(
    Guid Id,
    Guid BatchId,
    Guid AccountId,
    string FileName,
    int LineNumber,
    DateOnly BookedOn,
    AmountView Amount,
    string? Payee,
    string? Memo,
    string? Reference,
    IReadOnlyList<TransferCandidate> Transfers,
    IReadOnlyList<LedgerMatchView> Matches);

public sealed record TransferCandidate(Guid RowId, Guid AccountId, DateOnly BookedOn, AmountView Amount, string? Payee)
{
    public static TransferCandidate From(ImportRow row) =>
        new(row.Id, row.AccountId, row.BookedOn!.Value, AmountView.From(row.MinorUnits!.Value, row.Currency), row.Payee);
}

public sealed record LedgerMatchView(Guid EntryId, DateOnly BookedOn, string? Payee);

public sealed record SourceView(
    Guid RowId,
    Guid BatchId,
    Guid AccountId,
    string FileName,
    string Sha256,
    string Parser,
    DateTimeOffset ImportedAt,
    int LineNumber,
    IReadOnlyList<string> Header,
    IReadOnlyList<string> Cells,
    string Status)
{
    public static SourceView From(ImportSource source) =>
        new(
            source.Row.Id,
            source.Batch.Id,
            source.Row.AccountId,
            source.Batch.FileName,
            source.Batch.FileSha256,
            source.Batch.Parser,
            source.Batch.CreatedAt,
            source.Row.LineNumber,
            source.Batch.Header,
            source.Row.Cells,
            source.Row.Status.ToString().ToLowerInvariant());
}

public sealed record AccountSources(int Imported, int ByHand, IReadOnlyList<BatchView> Batches);
