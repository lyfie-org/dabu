namespace Dabu.Core.Ledger;

public sealed record AccountBalance(Guid AccountId, string Currency, long MinorUnits);
