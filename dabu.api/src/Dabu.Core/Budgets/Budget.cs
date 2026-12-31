namespace Dabu.Core.Budgets;

public sealed record Budget(
    Guid Id,
    Guid OwnerId,
    Guid CategoryId,
    string Currency,
    int? RolloverFrom,
    DateTimeOffset CreatedAt,
    IReadOnlyList<BudgetLimit> Limits)
{
    public long LimitIn(int month) =>
        (Limits.LastOrDefault(limit => limit.FromMonth <= month) ?? Limits[0]).MinorUnits;
}

public sealed record BudgetLimit(int FromMonth, long MinorUnits);
