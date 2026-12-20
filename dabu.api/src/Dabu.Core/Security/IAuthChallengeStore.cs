namespace Dabu.Core.Security;

public interface IAuthChallengeStore
{
    Task<string> CreateAsync(ChallengeKind kind, Guid? userId, string? state, TimeSpan lifetime, CancellationToken cancellationToken);

    Task<AuthChallenge?> FindAsync(string token, ChallengeKind kind, CancellationToken cancellationToken);

    Task<AuthChallenge?> FindLatestForUserAsync(Guid userId, ChallengeKind kind, CancellationToken cancellationToken);

    Task<int> RecordAttemptAsync(string token, CancellationToken cancellationToken);

    Task RemoveAsync(string token, CancellationToken cancellationToken);

    Task RemoveForUserAsync(Guid userId, ChallengeKind kind, CancellationToken cancellationToken);
}
