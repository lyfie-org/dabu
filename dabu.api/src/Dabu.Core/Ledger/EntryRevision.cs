namespace Dabu.Core.Ledger;

public sealed record EntryRevision(int Revision, string Change, DateTimeOffset RecordedAt, Guid? RecordedBy, string Snapshot);
