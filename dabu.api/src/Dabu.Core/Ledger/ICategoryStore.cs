using Dabu.Core.Audit;

namespace Dabu.Core.Ledger;

public interface ICategoryStore
{
    Task<IReadOnlyList<Category>> ListAsync(Guid householdId, CancellationToken cancellationToken);

    Task<bool> TryCreateAsync(Category category, Actor actor, CancellationToken cancellationToken);

    Task<bool> TryUpdateAsync(Guid householdId, Guid id, string name, Guid? parentId, Actor actor, CancellationToken cancellationToken);

    Task<CategoryRemoval> RemoveAsync(Guid householdId, Guid id, Actor actor, CancellationToken cancellationToken);
}
