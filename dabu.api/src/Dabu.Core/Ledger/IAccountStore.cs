using Dabu.Core.Audit;

namespace Dabu.Core.Ledger;

public interface IAccountStore
{
    Task<IReadOnlyList<Account>> ListVisibleAsync(Guid userId, CancellationToken cancellationToken);

    Task<Account?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<EntryWriteOutcome> CreateAsync(Account account, Entry? opening, Actor actor, CancellationToken cancellationToken);

    Task UpdateAsync(Guid id, string name, bool closed, Actor actor, CancellationToken cancellationToken);

    Task<IReadOnlyList<AccountBalance>> BalancesAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> SharedWithAsync(Guid accountId, CancellationToken cancellationToken);

    Task ShareAsync(Guid accountId, Guid userId, Actor actor, CancellationToken cancellationToken);

    Task UnshareAsync(Guid accountId, Guid userId, Actor actor, CancellationToken cancellationToken);
}
