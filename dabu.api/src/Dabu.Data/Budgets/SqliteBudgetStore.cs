using Dabu.Core.Audit;
using Dabu.Core.Budgets;
using Dabu.Data.Audit;
using Dapper;

namespace Dabu.Data.Budgets;

internal sealed class SqliteBudgetStore(SqliteDatabase database, SqliteWriter writer, TimeProvider time) : IBudgetStore
{
    public async Task<IReadOnlyList<Budget>> ListAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var budgets = await connection.QueryAsync<BudgetRecord>(new CommandDefinition(
            """
            select budget.id, budget.owner_id, budget.category_id, budget.currency, budget.rollover_from, budget.created_at
            from budget join category on category.id = budget.category_id
            where budget.owner_id = @ownerId
            order by category.name collate nocase
            """,
            new { ownerId },
            cancellationToken: cancellationToken));
        var limits = (await connection.QueryAsync<LimitRecord>(new CommandDefinition(
                """
                select budget_limit.budget_id, budget_limit.from_month, budget_limit.minor_units
                from budget_limit join budget on budget.id = budget_limit.budget_id
                where budget.owner_id = @ownerId
                order by budget_limit.from_month
                """,
                new { ownerId },
                cancellationToken: cancellationToken)))
            .ToLookup(limit => limit.BudgetId, limit => new BudgetLimit(limit.FromMonth, limit.MinorUnits));
        return budgets.Select(budget => budget.ToBudget(limits[budget.Id].ToList())).ToList();
    }

    public Task<bool> TrySaveAsync(Budget budget, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var taken = await connection.ExecuteScalarAsync<bool>(
                """
                select exists (select 1 from budget where owner_id = @OwnerId and category_id = @CategoryId and id <> @Id)
                    or exists (select 1 from budget where id = @Id and owner_id <> @OwnerId)
                """,
                budget,
                transaction);
            if (taken)
            {
                return false;
            }

            await connection.ExecuteAsync(
                """
                insert into budget (id, owner_id, category_id, currency, rollover_from, created_at)
                values (@Id, @OwnerId, @CategoryId, @Currency, @RolloverFrom, @CreatedAt)
                on conflict (id) do update set category_id = excluded.category_id, rollover_from = excluded.rollover_from
                """,
                budget,
                transaction);
            await connection.ExecuteAsync(
                """
                insert into budget_limit (budget_id, from_month, minor_units)
                values (@BudgetId, @FromMonth, @MinorUnits)
                on conflict (budget_id, from_month) do update set minor_units = excluded.minor_units
                """,
                budget.Limits.Select(limit => new { BudgetId = budget.Id, limit.FromMonth, limit.MinorUnits }),
                transaction);
            await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "budget.saved", budget.Id.ToString());
            return true;
        }, cancellationToken);

    public Task<bool> RemoveAsync(Guid ownerId, Guid id, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            await connection.ExecuteAsync(
                "delete from budget_limit where budget_id in (select id from budget where owner_id = @ownerId and id = @id)",
                new { ownerId, id },
                transaction);
            var removed = await connection.ExecuteAsync(
                "delete from budget where owner_id = @ownerId and id = @id",
                new { ownerId, id },
                transaction) == 1;
            if (removed)
            {
                await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "budget.removed", id.ToString());
            }

            return removed;
        }, cancellationToken);

    private sealed record LimitRecord(Guid BudgetId, int FromMonth, long MinorUnits);

    private sealed record BudgetRecord(Guid Id, Guid OwnerId, Guid CategoryId, string Currency, int? RolloverFrom, DateTimeOffset CreatedAt)
    {
        public Budget ToBudget(IReadOnlyList<BudgetLimit> limits) => new(Id, OwnerId, CategoryId, Currency, RolloverFrom, CreatedAt, limits);
    }
}
