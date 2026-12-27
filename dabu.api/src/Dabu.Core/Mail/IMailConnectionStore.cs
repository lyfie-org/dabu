using Dabu.Core.Audit;

namespace Dabu.Core.Mail;

public interface IMailConnectionStore
{
    Task<MailConnection?> FindForUserAsync(Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<MailConnection>> ListAsync(CancellationToken cancellationToken);

    Task SaveAsync(MailConnection connection, string? password, Actor actor, CancellationToken cancellationToken);

    Task<string> PasswordAsync(Guid connectionId, CancellationToken cancellationToken);

    Task RecordCheckAsync(Guid connectionId, MailCheck check, CancellationToken cancellationToken);

    Task<bool> RemoveAsync(Guid userId, Actor actor, CancellationToken cancellationToken);
}
