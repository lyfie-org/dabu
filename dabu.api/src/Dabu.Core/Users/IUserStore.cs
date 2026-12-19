using Dabu.Core.Audit;

namespace Dabu.Core.Users;

public interface IUserStore
{
    Task<bool> AnyAsync(CancellationToken cancellationToken);

    Task<bool> TryCreateFirstAsync(User user, string householdName, Actor actor, CancellationToken cancellationToken);

    Task<bool> TryCreateMemberAsync(User user, Actor actor, CancellationToken cancellationToken);

    Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<User?> FindByUserNameAsync(string userName, CancellationToken cancellationToken);

    Task<IReadOnlyList<User>> ListHouseholdAsync(Guid householdId, CancellationToken cancellationToken);

    Task SetDisabledAsync(Guid id, bool disabled, Actor actor, CancellationToken cancellationToken);
}
