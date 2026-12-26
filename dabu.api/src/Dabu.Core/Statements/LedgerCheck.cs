using Dabu.Core.Imports;
using Dabu.Core.Ledger;

namespace Dabu.Core.Statements;

public sealed class LedgerCheck(IStatementStore statements, IEntryStore entries, IImportStore imports)
{
    public const int StatementsChecked = 12;

    private static readonly Guid LastEntryOfDay = new("ffffffff-ffff-ffff-ffff-ffffffffffff");

    public async Task<Reconciliation> ReconcileAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var checks = new List<StatementCheck>();
        foreach (var statement in await statements.LatestAsync(accountId, StatementsChecked, cancellationToken))
        {
            var closing = await BalanceOnAsync(accountId, statement.To, cancellationToken);
            long? opening = statement.From is { } from ? await BalanceOnAsync(accountId, from.AddDays(-1), cancellationToken) : null;
            checks.Add(new StatementCheck(statement, closing, opening));
        }

        var reconciliation = new Reconciliation(checks, 0, 0);
        var unverified = await entries.CountAccountPostingsAfterAsync(accountId, reconciliation.MatchesThrough, cancellationToken);
        var waiting = reconciliation.Latest is { } latest ? await imports.PendingForAccountThroughAsync(accountId, latest.Statement.To, cancellationToken) : 0;
        return reconciliation with { Unverified = unverified, WaitingForReview = waiting };
    }

    private Task<long> BalanceOnAsync(Guid accountId, DateOnly on, CancellationToken cancellationToken) =>
        entries.BalanceThroughAsync(accountId, new EntryCursor(on, LastEntryOfDay), cancellationToken);
}
