namespace Dabu.Core.Jobs;

public interface IJobQueue
{
    Task EnqueueAsync(string kind, string idempotencyKey, DateTimeOffset runAt, CancellationToken cancellationToken);

    Task<Job?> ClaimAsync(string workerId, TimeSpan lease, CancellationToken cancellationToken);

    Task CompleteAsync(Guid id, CancellationToken cancellationToken);

    Task RetryAsync(Guid id, string error, DateTimeOffset runAt, CancellationToken cancellationToken);

    Task FailAsync(Guid id, string error, CancellationToken cancellationToken);
}
