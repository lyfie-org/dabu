using Dabu.Api.Jobs;
using Dabu.Core.Jobs;
using Dabu.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dabu.Tests;

public sealed class JobRunnerTests : IDisposable
{
    private readonly DataServices data = new();
    private readonly CountingJob job = new();
    private readonly JobRunner runner;
    private readonly IJobQueue queue;

    public JobRunnerTests()
    {
        queue = data.Get<IJobQueue>();
        runner = new JobRunner(queue, [job], data.Time, NullLogger<JobRunner>.Instance);
    }

    [Fact]
    public async Task ADueJobRunsOnce()
    {
        await queue.EnqueueAsync(CountingJob.JobKind, "count:1", data.Time.GetUtcNow(), Requests.Cancellation);

        await runner.RunDueAsync(Requests.Cancellation);
        await runner.RunDueAsync(Requests.Cancellation);

        Assert.Equal(1, job.Runs);
    }

    [Fact]
    public async Task EnqueueingTheSameKeyTwiceRunsOnce()
    {
        await queue.EnqueueAsync(CountingJob.JobKind, "count:1", data.Time.GetUtcNow(), Requests.Cancellation);
        await queue.EnqueueAsync(CountingJob.JobKind, "count:1", data.Time.GetUtcNow(), Requests.Cancellation);

        await runner.RunDueAsync(Requests.Cancellation);

        Assert.Equal(1, job.Runs);
    }

    [Fact]
    public async Task AFutureJobWaitsUntilItIsDue()
    {
        await queue.EnqueueAsync(CountingJob.JobKind, "count:1", data.Time.GetUtcNow().AddHours(1), Requests.Cancellation);

        await runner.RunDueAsync(Requests.Cancellation);
        data.Time.Advance(TimeSpan.FromHours(1));
        await runner.RunDueAsync(Requests.Cancellation);

        Assert.Equal(1, job.Runs);
    }

    [Fact]
    public async Task AFailingJobIsRetriedWithBackoffAndThenGivenUp()
    {
        job.FailuresLeft = int.MaxValue;
        await queue.EnqueueAsync(CountingJob.JobKind, "count:1", data.Time.GetUtcNow(), Requests.Cancellation);

        await runner.RunDueAsync(Requests.Cancellation);
        await runner.RunDueAsync(Requests.Cancellation);
        var runsBeforeBackoff = job.Runs;
        for (var attempt = 0; attempt < 10; attempt++)
        {
            data.Time.Advance(TimeSpan.FromHours(1));
            await runner.RunDueAsync(Requests.Cancellation);
        }

        Assert.Equal(1, runsBeforeBackoff);
        Assert.Equal(JobRunner.MaxAttempts, job.Runs);
    }

    [Fact]
    public async Task AJobThatFailsOnceSucceedsOnRetry()
    {
        job.FailuresLeft = 1;
        await queue.EnqueueAsync(CountingJob.JobKind, "count:1", data.Time.GetUtcNow(), Requests.Cancellation);

        await runner.RunDueAsync(Requests.Cancellation);
        data.Time.Advance(TimeSpan.FromMinutes(2));
        await runner.RunDueAsync(Requests.Cancellation);
        data.Time.Advance(TimeSpan.FromHours(1));
        await runner.RunDueAsync(Requests.Cancellation);

        Assert.Equal(2, job.Runs);
    }

    public void Dispose() => data.Dispose();

    private sealed class CountingJob : IJobHandler
    {
        public const string JobKind = "count";

        public int Runs { get; private set; }

        public int FailuresLeft { get; set; }

        public string Kind => JobKind;

        public Task RunAsync(CancellationToken cancellationToken)
        {
            Runs++;
            if (FailuresLeft > 0)
            {
                FailuresLeft--;
                throw new InvalidOperationException("The counting job was told to fail.");
            }

            return Task.CompletedTask;
        }
    }
}
