using Dabu.Core.Audit;

namespace Dabu.Core.Security;

public interface ITwoFactorStore
{
    Task<TotpState?> GetTotpAsync(Guid userId, CancellationToken cancellationToken);

    Task BeginTotpAsync(Guid userId, byte[] secret, Actor actor, CancellationToken cancellationToken);

    Task ConfirmTotpAsync(Guid userId, long step, IReadOnlyList<byte[]> recoveryCodeHashes, Actor actor, CancellationToken cancellationToken);

    Task<bool> TryUseTotpStepAsync(Guid userId, long step, CancellationToken cancellationToken);

    Task DisableTotpAsync(Guid userId, Actor actor, CancellationToken cancellationToken);

    Task<int> CountRecoveryCodesAsync(Guid userId, CancellationToken cancellationToken);

    Task ReplaceRecoveryCodesAsync(Guid userId, IReadOnlyList<byte[]> hashes, Actor actor, CancellationToken cancellationToken);

    Task<bool> TryUseRecoveryCodeAsync(Guid userId, byte[] hash, CancellationToken cancellationToken);
}
