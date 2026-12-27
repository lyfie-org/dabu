using Dabu.Api.Mail;
using Dabu.Api.Rates;
using Dabu.Api.Updates;
using Dabu.Core.Jobs;

namespace Dabu.Api.Jobs;

public sealed class JobWorker(
    IJobQueue queue,
    JobRunner runner,
    IHostEnvironment environment,
    TimeProvider time,
    ILogger<JobWorker> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ScheduleDailyJobsAsync(stoppingToken);
                await runner.RunDueAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "The background job worker hit an error and will try again in a minute");
            }

            await Task.Delay(PollInterval, time, stoppingToken);
        }
    }

    private async Task ScheduleDailyJobsAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var day = now.ToString("yyyy-MM-dd");
        await queue.EnqueueAsync(HousekeepingJob.JobKind, $"{HousekeepingJob.JobKind}:{day}", now, cancellationToken);
        var slot = now.ToUnixTimeSeconds() / (long)MailPollJob.Interval.TotalSeconds;
        await queue.EnqueueAsync(MailPollJob.JobKind, $"{MailPollJob.JobKind}:{slot}", now, cancellationToken);
        if (!environment.IsDevelopment())
        {
            await queue.EnqueueAsync(UpdateCheckJob.JobKind, $"{UpdateCheckJob.JobKind}:{day}", now, cancellationToken);
            await queue.EnqueueAsync(RateFetcher.JobKind, $"{RateFetcher.JobKind}:{day}", now, cancellationToken);
        }
    }
}
