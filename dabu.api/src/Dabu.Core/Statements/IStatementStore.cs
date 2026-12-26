using Dabu.Core.Audit;

namespace Dabu.Core.Statements;

public interface IStatementStore
{
    Task<bool> AddAsync(Statement statement, Actor actor, CancellationToken cancellationToken);

    Task<IReadOnlyList<Statement>> LatestAsync(Guid accountId, int limit, CancellationToken cancellationToken);

    Task<Statement?> FindAsync(Guid householdId, Guid id, CancellationToken cancellationToken);

    Task<Statement?> ForBatchAsync(Guid batchId, CancellationToken cancellationToken);

    Task<bool> RemoveAsync(Guid householdId, Guid id, Actor actor, CancellationToken cancellationToken);
}
