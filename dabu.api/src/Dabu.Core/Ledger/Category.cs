namespace Dabu.Core.Ledger;

public sealed record Category(Guid Id, Guid HouseholdId, Guid? ParentId, string Name, DateTimeOffset CreatedAt);
