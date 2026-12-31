using Dabu.Core.Audit;

namespace Dabu.Core.Budgets;

public interface IBudgetStore
{
    Task<IReadOnlyList<Budget>> ListAsync(Guid ownerId, CancellationToken cancellationToken);

    Task<bool> TrySaveAsync(Budget budget, Actor actor, CancellationToken cancellationToken);

    Task<bool> RemoveAsync(Guid ownerId, Guid id, Actor actor, CancellationToken cancellationToken);
}
