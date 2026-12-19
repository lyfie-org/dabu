namespace Dabu.Core.Users;

public interface ISessionStore
{
    Task<IReadOnlyList<SessionSummary>> ListAsync(Guid userId, CancellationToken cancellationToken);

    Task<bool> EndAsync(Guid userId, string sessionId, CancellationToken cancellationToken);

    Task<int> EndAllExceptAsync(Guid userId, string keepSessionId, CancellationToken cancellationToken);
}
