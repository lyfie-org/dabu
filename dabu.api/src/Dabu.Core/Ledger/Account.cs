namespace Dabu.Core.Ledger;

public sealed record Account(
    Guid Id,
    Guid HouseholdId,
    Guid OwnerId,
    string Name,
    AccountKind Kind,
    string Currency,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ClosedAt);
