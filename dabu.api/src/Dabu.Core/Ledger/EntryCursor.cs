namespace Dabu.Core.Ledger;

public sealed record EntryCursor(DateOnly BookedOn, Guid EntryId);
