namespace Dabu.Core.Home;

public interface IHomeLayoutStore
{
    Task<IReadOnlyList<HomeCard>> GetAsync(Guid userId, CancellationToken cancellationToken);

    Task SaveAsync(Guid userId, IReadOnlyList<HomeCard> cards, CancellationToken cancellationToken);
}
