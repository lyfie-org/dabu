namespace Dabu.Core.Ledger;

public sealed record Entry(
    Guid Id,
    Guid HouseholdId,
    DateOnly BookedOn,
    string? Payee,
    string? Memo,
    int Revision,
    Guid CreatedBy,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<Posting> Postings,
    IReadOnlyList<string> Tags);
