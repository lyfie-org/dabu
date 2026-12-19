using Dabu.Core.Jobs;

namespace Dabu.Api.Jobs;

public sealed class HousekeepingJob(IHousekeeping housekeeping) : IJobHandler
{
    public const string JobKind = "housekeeping";

    public string Kind => JobKind;

    public Task RunAsync(CancellationToken cancellationToken) => housekeeping.RemoveExpiredAsync(cancellationToken);
}
