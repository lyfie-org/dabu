namespace Dabu.Core.Recurring;

public sealed record RecurringItem(
    Guid Id,
    Guid HouseholdId,
    Guid AccountId,
    string Name,
    string PayeeKey,
    Guid? CategoryId,
    long Amount,
    string Currency,
    Cadence Cadence,
    DateOnly FirstDue,
    int TolerancePercent,
    DateTimeOffset CreatedAt);
