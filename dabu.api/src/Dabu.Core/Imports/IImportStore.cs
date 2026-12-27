using Dabu.Core.Audit;
using Dabu.Core.Ledger;
using Dabu.Core.Statements;

namespace Dabu.Core.Imports;

public interface IImportStore
{
    Task SaveFileAsync(EvidenceFile file, byte[] content, CancellationToken cancellationToken);

    Task<EvidenceFile?> FindFileAsync(Guid householdId, string sha256, CancellationToken cancellationToken);

    Stream OpenFile(string sha256);

    Task<ImportWriteOutcome> CreateBatchAsync(
        ImportBatch batch,
        IReadOnlyList<ImportRow> rows,
        Statement? statement,
        Actor actor,
        CancellationToken cancellationToken);

    Task<TrueUp> TrueUpAsync(Guid batchId, CancellationToken cancellationToken);

    Task<int> PendingForAccountThroughAsync(Guid accountId, DateOnly through, CancellationToken cancellationToken);

    Task<ImportBatch?> FindBatchAsync(Guid householdId, Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ImportBatch>> ListBatchesAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<ImportRow>> UnreadableRowsAsync(Guid batchId, CancellationToken cancellationToken);

    Task<bool> DiscardBatchAsync(Guid householdId, Guid id, Actor actor, CancellationToken cancellationToken);

    Task<PendingRows> PendingAsync(Guid householdId, IReadOnlyCollection<Guid> accountIds, int limit, CancellationToken cancellationToken);

    Task<ImportRow?> FindRowAsync(Guid householdId, Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ImportRow>> TransferCandidatesAsync(ImportRow row, IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<LedgerMatch>> LedgerMatchesAsync(ImportRow row, CancellationToken cancellationToken);

    Task<ImportWriteOutcome> AcceptAsync(IReadOnlyList<Guid> rowIds, Entry entry, Actor actor, CancellationToken cancellationToken);

    Task<ImportWriteOutcome> LinkAsync(Guid rowId, Guid entryId, Actor actor, CancellationToken cancellationToken);

    Task<ImportWriteOutcome> SkipAsync(Guid rowId, Actor actor, CancellationToken cancellationToken);

    Task<ImportWriteOutcome> RestoreAsync(Guid rowId, Actor actor, CancellationToken cancellationToken);

    Task<IReadOnlyList<ImportSource>> SourcesOfEntryAsync(Guid householdId, Guid entryId, CancellationToken cancellationToken);

    Task<int> ImportedEntryCountAsync(Guid accountId, CancellationToken cancellationToken);
}
