namespace Dabu.Core.Users;

public interface IUserStore
{
    Task<bool> AnyAsync(CancellationToken cancellationToken);

    Task<bool> TryCreateFirstAsync(User user, CancellationToken cancellationToken);

    Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<User?> FindByUserNameAsync(string userName, CancellationToken cancellationToken);
}
