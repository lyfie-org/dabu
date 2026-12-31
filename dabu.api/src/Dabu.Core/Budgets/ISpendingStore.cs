namespace Dabu.Core.Budgets;

public interface ISpendingStore
{
    Task<IReadOnlyList<SpendingTotal>> ByCategoryAsync(
        SpendingScope scope,
        IReadOnlyCollection<Guid> categoryIds,
        DateOnly from,
        DateOnly to,
        int monthStartDay,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<SpendingTotal>> UncategorizedAsync(SpendingScope scope, DateOnly from, DateOnly to, CancellationToken cancellationToken);
}

public sealed record SpendingScope(Guid HouseholdId, IReadOnlyCollection<Guid> VisibleAccountIds);

public sealed record SpendingTotal(Guid? CategoryId, int Month, string Currency, long MinorUnits);
