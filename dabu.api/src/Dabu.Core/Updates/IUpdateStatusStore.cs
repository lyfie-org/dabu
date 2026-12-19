namespace Dabu.Core.Updates;

public interface IUpdateStatusStore
{
    Task<UpdateStatus?> GetAsync(CancellationToken cancellationToken);

    Task SaveAsync(UpdateStatus status, CancellationToken cancellationToken);
}
