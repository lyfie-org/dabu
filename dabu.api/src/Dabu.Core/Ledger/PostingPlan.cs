namespace Dabu.Core.Ledger;

public sealed record PostingPlan(IReadOnlyList<Posting> Postings, string? Error)
{
    public static PostingPlan Rejected(string error) => new([], error);
}
