using Dabu.Api.Ledger;
using Dabu.Core.Statements;

namespace Dabu.Api.Statements;

public sealed record StatementCheckView(
    Guid Id,
    Guid? BatchId,
    DateOnly? From,
    DateOnly To,
    AmountView? Opening,
    AmountView Closing,
    AmountView Ledger,
    AmountView Difference,
    AmountView? OpeningDifference,
    bool Matches)
{
    public static StatementCheckView Of(StatementCheck check)
    {
        var statement = check.Statement;
        return new StatementCheckView(
            statement.Id,
            statement.BatchId,
            statement.From,
            statement.To,
            statement.Opening is { } opening ? AmountView.From(opening, statement.Currency) : null,
            AmountView.From(statement.Closing, statement.Currency),
            AmountView.From(check.LedgerClosing, statement.Currency),
            AmountView.From(check.Difference, statement.Currency),
            check.OpeningDifference is { } openingDifference ? AmountView.From(openingDifference, statement.Currency) : null,
            check.Matches);
    }
}

public sealed record ReconciliationView(
    Guid AccountId,
    DateOnly? MatchesThrough,
    StatementCheckView? Latest,
    int Unverified,
    int WaitingForReview,
    IReadOnlyList<StatementCheckView> Statements)
{
    public static ReconciliationView From(Guid accountId, Reconciliation reconciliation)
    {
        var checks = reconciliation.Checks.Select(StatementCheckView.Of).ToList();
        return new ReconciliationView(
            accountId,
            reconciliation.MatchesThrough,
            checks.FirstOrDefault(),
            reconciliation.Unverified,
            reconciliation.WaitingForReview,
            checks);
    }
}
