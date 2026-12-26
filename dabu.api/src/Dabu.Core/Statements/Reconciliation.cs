namespace Dabu.Core.Statements;

public sealed record Reconciliation(IReadOnlyList<StatementCheck> Checks, int Unverified, int WaitingForReview)
{
    public StatementCheck? Latest => Checks.Count == 0 ? null : Checks[0];

    public DateOnly? MatchesThrough => Checks.FirstOrDefault(check => check.Matches)?.Statement.To;
}
