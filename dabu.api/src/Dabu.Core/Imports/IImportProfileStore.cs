using Dabu.Core.Audit;

namespace Dabu.Core.Imports;

public interface IImportProfileStore
{
    Task<IReadOnlyList<ImportProfile>> ListAsync(Guid householdId, CancellationToken cancellationToken);

    Task<bool> SaveAsync(ImportProfile profile, Actor actor, CancellationToken cancellationToken);

    Task<bool> RemoveAsync(Guid householdId, Guid id, Actor actor, CancellationToken cancellationToken);
}
