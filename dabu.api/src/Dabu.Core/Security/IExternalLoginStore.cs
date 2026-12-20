using Dabu.Core.Audit;

namespace Dabu.Core.Security;

public interface IExternalLoginStore
{
    Task<Guid?> FindUserAsync(string issuer, string subject, CancellationToken cancellationToken);

    Task<IReadOnlyList<ExternalLogin>> ListAsync(Guid userId, CancellationToken cancellationToken);

    Task<bool> TryLinkAsync(ExternalLogin login, Actor actor, CancellationToken cancellationToken);

    Task<bool> UnlinkAllAsync(Guid userId, Actor actor, CancellationToken cancellationToken);
}
