using Dabu.Core.Audit;
using Dabu.Core.Statements;
using Dabu.Data.Audit;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Dabu.Data.Statements;

internal sealed class SqliteStatementStore(SqliteDatabase database, SqliteWriter writer, TimeProvider time) : IStatementStore
{
    private const string SelectStatement =
        """
        select id, household_id, account_id, batch_id, period_from, period_to, opening_minor_units, closing_minor_units, currency,
            created_by, created_at
        from statement
        """;

    public Task<bool> AddAsync(Statement statement, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            if (!await InsertAsync(connection, transaction, statement))
            {
                return false;
            }

            await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "statement.added", statement.Id.ToString());
            return true;
        }, cancellationToken);

    public async Task<IReadOnlyList<Statement>> LatestAsync(Guid accountId, int limit, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var statements = await connection.QueryAsync<StatementRecord>(new CommandDefinition(
            $"{SelectStatement} where account_id = @accountId order by period_to desc, created_at desc limit @limit",
            new { accountId, limit },
            cancellationToken: cancellationToken));
        return statements.Select(statement => statement.ToStatement()).ToList();
    }

    public async Task<Statement?> FindAsync(Guid householdId, Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var statement = await connection.QuerySingleOrDefaultAsync<StatementRecord>(new CommandDefinition(
            $"{SelectStatement} where household_id = @householdId and id = @id",
            new { householdId, id },
            cancellationToken: cancellationToken));
        return statement?.ToStatement();
    }

    public async Task<Statement?> ForBatchAsync(Guid batchId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var statement = await connection.QuerySingleOrDefaultAsync<StatementRecord>(new CommandDefinition(
            $"{SelectStatement} where batch_id = @batchId",
            new { batchId },
            cancellationToken: cancellationToken));
        return statement?.ToStatement();
    }

    public Task<bool> RemoveAsync(Guid householdId, Guid id, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var removed = await connection.ExecuteAsync(
                "delete from statement where household_id = @householdId and id = @id and batch_id is null",
                new { householdId, id },
                transaction) == 1;
            if (removed)
            {
                await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "statement.removed", id.ToString());
            }

            return removed;
        }, cancellationToken);

    internal static async Task<bool> InsertAsync(SqliteConnection connection, SqliteTransaction transaction, Statement statement) =>
        await connection.ExecuteAsync(
            """
            insert into statement (id, household_id, account_id, batch_id, period_from, period_to, opening_minor_units, closing_minor_units,
                currency, created_by, created_at)
            values (@Id, @HouseholdId, @AccountId, @BatchId, @From, @To, @Opening, @Closing, @Currency, @CreatedBy, @CreatedAt)
            on conflict (id) do nothing
            """,
            statement,
            transaction) == 1;

    private sealed record StatementRecord(
        Guid Id,
        Guid HouseholdId,
        Guid AccountId,
        Guid? BatchId,
        DateOnly? PeriodFrom,
        DateOnly PeriodTo,
        long? OpeningMinorUnits,
        long ClosingMinorUnits,
        string Currency,
        Guid CreatedBy,
        DateTimeOffset CreatedAt)
    {
        public Statement ToStatement() =>
            new(Id, HouseholdId, AccountId, BatchId, PeriodFrom, PeriodTo, OpeningMinorUnits, ClosingMinorUnits, Currency, CreatedBy, CreatedAt);
    }
}
