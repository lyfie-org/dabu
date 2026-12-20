namespace Dabu.Core.Ledger;

public sealed record Posting(Guid Id, PostingKind Kind, Guid? AccountId, Guid? CategoryId, long MinorUnits, string Currency);
