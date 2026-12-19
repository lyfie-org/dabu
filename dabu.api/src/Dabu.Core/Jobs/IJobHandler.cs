namespace Dabu.Core.Jobs;

public interface IJobHandler
{
    string Kind { get; }

    Task RunAsync(CancellationToken cancellationToken);
}
