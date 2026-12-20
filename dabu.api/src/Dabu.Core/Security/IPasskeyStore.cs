using Dabu.Core.Audit;

namespace Dabu.Core.Security;

public interface IPasskeyStore
{
    Task<IReadOnlyList<Passkey>> ListAsync(Guid userId, CancellationToken cancellationToken);

    Task<Passkey?> FindAsync(byte[] id, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(byte[] id, CancellationToken cancellationToken);

    Task AddAsync(Passkey passkey, Actor actor, CancellationToken cancellationToken);

    Task RecordUseAsync(byte[] id, long signCount, DateTimeOffset usedAt, CancellationToken cancellationToken);

    Task<bool> RemoveAsync(Guid userId, byte[] id, Actor actor, CancellationToken cancellationToken);
}
