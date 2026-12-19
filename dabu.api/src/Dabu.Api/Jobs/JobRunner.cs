using Dabu.Core.Jobs;

namespace Dabu.Api.Jobs;

public sealed class JobRunner(IJobQueue queue, IEnumerable<IJobHandler> handlers, TimeProvider time, ILogger<JobRunner> logger)
{
    public const int MaxAttempts = 5;

    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);
    private static readonly string WorkerId = $"{Environment.MachineName}:{Environment.ProcessId}";

    private readonly Dictionary<string, IJobHandler> handlersByKind = handlers.ToDictionary(handler => handler.Kind);

    public async Task RunDueAsync(CancellationToken cancellationToken)
    {
        while (await queue.ClaimAsync(WorkerId, Lease, cancellationToken) is { } job)
        {
            await RunAsync(job, cancellationToken);
        }
    }

    private async Task RunAsync(Job job, CancellationToken cancellationToken)
    {
        if (!handlersByKind.TryGetValue(job.Kind, out var handler))
        {
            await queue.FailAsync(job.Id, $"No handler is registered for jobs of kind {job.Kind}.", cancellationToken);
            return;
        }

        try
        {
            await handler.RunAsync(cancellationToken);
            await queue.CompleteAsync(job.Id, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Job {Kind} failed on attempt {Attempt} of {MaxAttempts}", job.Kind, job.Attempts, MaxAttempts);
            if (job.Attempts >= MaxAttempts)
            {
                await queue.FailAsync(job.Id, exception.Message, cancellationToken);
            }
            else
            {
                await queue.RetryAsync(job.Id, exception.Message, time.GetUtcNow() + Backoff(job.Attempts), cancellationToken);
            }
        }
    }

    private static TimeSpan Backoff(int attempt) => TimeSpan.FromMinutes(Math.Pow(2, attempt));
}
