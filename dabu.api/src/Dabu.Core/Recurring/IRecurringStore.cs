using Dabu.Core.Audit;

namespace Dabu.Core.Recurring;

public interface IRecurringStore
{
    Task<IReadOnlyList<RecurringItem>> ListAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken);

    Task<RecurringItem?> FindAsync(Guid householdId, Guid id, CancellationToken cancellationToken);

    Task SaveAsync(RecurringItem item, Actor actor, CancellationToken cancellationToken);

    Task<bool> RemoveAsync(Guid householdId, Guid id, Actor actor, CancellationToken cancellationToken);

    Task DismissAsync(Guid householdId, Guid accountId, string payeeKey, Actor actor, CancellationToken cancellationToken);

    Task<IReadOnlySet<(Guid AccountId, string PayeeKey)>> DismissedAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<Charge>> ChargesAsync(IReadOnlyCollection<Guid> accountIds, DateOnly from, DateOnly to, CancellationToken cancellationToken);
}
