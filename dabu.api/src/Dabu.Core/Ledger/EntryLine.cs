namespace Dabu.Core.Ledger;

public sealed record EntryLine(Guid? AccountId, Guid? CategoryId, string Amount, string? Currency);
