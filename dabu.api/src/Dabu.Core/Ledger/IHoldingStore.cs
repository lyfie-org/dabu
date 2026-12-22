using Dabu.Core.Audit;

namespace Dabu.Core.Ledger;

public interface IHoldingStore
{
    Task<IReadOnlyList<Holding>> ListAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken);

    Task<Holding?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task SaveAsync(Holding holding, Actor actor, CancellationToken cancellationToken);

    Task<bool> RemoveAsync(Guid accountId, Guid id, Actor actor, CancellationToken cancellationToken);
}
