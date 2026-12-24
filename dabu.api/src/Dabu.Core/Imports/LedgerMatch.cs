namespace Dabu.Core.Imports;

public sealed record LedgerMatch(Guid EntryId, DateOnly BookedOn, string? Payee);
