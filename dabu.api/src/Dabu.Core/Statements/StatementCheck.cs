namespace Dabu.Core.Statements;

public sealed record StatementCheck(Statement Statement, long LedgerClosing, long? LedgerOpening)
{
    public long Difference => Statement.Closing - LedgerClosing;

    public bool Matches => Difference == 0;

    public long? OpeningDifference => Statement.Opening is { } opening && LedgerOpening is { } ledgerOpening ? opening - ledgerOpening : null;
}
