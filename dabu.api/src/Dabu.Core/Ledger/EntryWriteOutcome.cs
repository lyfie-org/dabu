namespace Dabu.Core.Ledger;

public enum EntryWriteOutcome
{
    Created,
    AlreadyExists,
    IdTaken,
    Updated,
    Deleted,
    NotFound,
    Stale,
}
