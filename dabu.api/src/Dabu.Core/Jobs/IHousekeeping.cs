namespace Dabu.Core.Jobs;

public interface IHousekeeping
{
    Task RemoveExpiredAsync(CancellationToken cancellationToken);
}
