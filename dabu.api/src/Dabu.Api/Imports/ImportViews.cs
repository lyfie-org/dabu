using Dabu.Api.Ledger;
using Dabu.Core.Imports;
using Dabu.Core.Imports.Formats;
using Dabu.Core.Statements;

namespace Dabu.Api.Imports;

public sealed record FileView(
    string Sha256,
    string Name,
    string Format,
    int RowCount,
    int ColumnCount,
    IReadOnlyList<string[]> Rows,
    ColumnMapping? Guess,
    FormatView? Recognised,
    string? Currency)
{
    private const int PreviewRows = 40;
    private const int PreviewCellLength = 200;

    public static FileView From(string sha256, string name, StatementFile statement)
    {
        var preview = statement.Rows
            .Take(statement is StatementTable ? PreviewRows : PreviewRows + 1)
            .Select(row => row.Select(cell => cell.Length > PreviewCellLength ? cell[..PreviewCellLength] : cell).ToArray())
            .ToList();
        var (rowCount, columnCount, guess) = statement switch
        {
            StatementTable table => (table.Rows.Count, table.ColumnCount, table.Mapping ?? MappingGuess.From(table.Rows)),
            TransactionStatement transactions => (transactions.Records.Count, transactions.Header.Count, null),
            _ => throw new ArgumentOutOfRangeException(nameof(statement)),
        };
        return new FileView(
            sha256,
            name,
            FormatName(statement.Format),
            rowCount,
            columnCount,
            preview,
            guess,
            statement.Spec is { } spec ? FormatView.From(spec) : null,
            statement.Currency);
    }

    public static string FormatName(FileFormat format) => format.ToString().ToLowerInvariant();
}

public sealed record FormatView(string Id, int Version, string Name, string? Institution, string? Country, string File)
{
    public static FormatView From(FormatSpec spec) =>
        new(spec.Id, spec.Version, spec.Name, spec.Institution, spec.Country, spec.File.ToString().ToLowerInvariant());
}

public sealed record BatchView(
    Guid Id,
    Guid AccountId,
    string FileName,
    string Sha256,
    DateTimeOffset CreatedAt,
    string? ProfileName,
    ColumnMapping? Mapping,
    IReadOnlyList<string> Header,
    int Read,
    int Added,
    int Duplicates,
    int Unreadable,
    int Pending,
    int FromAlerts)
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
            batch.RowsPending,
            batch.RowsFromAlerts);
}

public sealed record BatchDetail(BatchView Batch, IReadOnlyList<UnreadableLine> Problems, StatementPeriodView? Statement);

public sealed record StatementPeriodView(DateOnly? From, DateOnly To, AmountView? Opening, AmountView Closing)
{
    public static StatementPeriodView Of(Statement statement) =>
        new(
            statement.From,
            statement.To,
            statement.Opening is { } opening ? AmountView.From(opening, statement.Currency) : null,
            AmountView.From(statement.Closing, statement.Currency));
}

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
    bool FromAlert,
    int LineNumber,
    DateOnly BookedOn,
    AmountView Amount,
    string? Payee,
    string? Memo,
    string? Reference,
    IReadOnlyList<TransferCandidate> Transfers,
    IReadOnlyList<LedgerMatchView> Matches,
    Suggestion? Suggestion);

public sealed record Suggestion(string? Payee, Guid? CategoryId, IReadOnlyList<string> Tags, IReadOnlyList<string> Rules, int? LearnedUses);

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

public sealed record AccountSources(int Imported, int ByHand, int Alerts, IReadOnlyList<BatchView> Batches);
