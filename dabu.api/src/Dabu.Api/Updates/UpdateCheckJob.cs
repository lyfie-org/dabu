using Dabu.Core.Jobs;

namespace Dabu.Api.Updates;

public sealed class UpdateCheckJob(UpdateChecker checker) : IJobHandler
{
    public const string JobKind = "update-check";

    public string Kind => JobKind;

    public Task RunAsync(CancellationToken cancellationToken) => checker.CheckAsync(cancellationToken);
}
