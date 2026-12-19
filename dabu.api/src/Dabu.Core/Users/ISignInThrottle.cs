namespace Dabu.Core.Users;

public interface ISignInThrottle
{
    Task<TimeSpan?> RetryAfterAsync(string userName, string? address, CancellationToken cancellationToken);

    Task RecordFailureAsync(string userName, string? address, CancellationToken cancellationToken);

    Task ClearAsync(string userName, CancellationToken cancellationToken);
}
