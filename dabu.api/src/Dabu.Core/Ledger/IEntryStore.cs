using Dabu.Core.Audit;

namespace Dabu.Core.Ledger;

public interface IEntryStore
{
    Task<EntryWriteOutcome> CreateAsync(Entry entry, Actor actor, CancellationToken cancellationToken);

    Task<Entry?> FindAsync(Guid householdId, Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Entry>> ListForAccountAsync(
        Guid accountId,
        EntryFilter filter,
        EntryCursor? before,
        int limit,
        CancellationToken cancellationToken);

    Task<SearchPage> SearchAsync(
        Guid householdId,
        string matchQuery,
        IReadOnlyCollection<Guid> visibleAccountIds,
        long? before,
        int limit,
        CancellationToken cancellationToken);

    Task<int> IndexUnsearchableAsync(CancellationToken cancellationToken);

    Task<long> BalanceThroughAsync(Guid accountId, EntryCursor through, CancellationToken cancellationToken);

    Task<int> CountAccountPostingsAfterAsync(Guid accountId, DateOnly? after, CancellationToken cancellationToken);

    Task<EntryWriteOutcome> UpdateAsync(Entry entry, int expectedRevision, Actor actor, CancellationToken cancellationToken);

    Task<EntryWriteOutcome> DeleteAsync(Guid householdId, Guid id, int expectedRevision, Actor actor, CancellationToken cancellationToken);

    Task<IReadOnlyList<EntryRevision>> RevisionsAsync(Guid householdId, Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<MonthTotal>> MonthTotalsAsync(Guid householdId, CancellationToken cancellationToken);

    Task RebuildMonthTotalsAsync(Guid householdId, CancellationToken cancellationToken);
}
