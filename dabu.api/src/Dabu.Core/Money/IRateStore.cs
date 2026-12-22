using Dabu.Core.Audit;

namespace Dabu.Core.Money;

public interface IRateStore
{
    Task<IReadOnlyList<ExchangeRate>> LatestAsync(DateOnly onOrBefore, CancellationToken cancellationToken);

    Task<IReadOnlyList<ExchangeRate>> ManualAsync(CancellationToken cancellationToken);

    Task SaveFetchedAsync(IReadOnlyList<ExchangeRate> rates, CancellationToken cancellationToken);

    Task SaveManualAsync(ExchangeRate rate, Actor actor, CancellationToken cancellationToken);

    Task<bool> RemoveManualAsync(string baseCurrency, string quote, DateOnly on, Actor actor, CancellationToken cancellationToken);
}
