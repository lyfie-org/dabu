using Dabu.Core.Audit;
using Dabu.Core.Ledger;
using Dabu.Data.Audit;
using Dapper;

namespace Dabu.Data.Ledger;

internal sealed class SqliteHoldingStore(SqliteDatabase database, SqliteWriter writer, TimeProvider time) : IHoldingStore
{
    private const string SelectHolding =
        "select id, account_id, name, quantity_scaled, price_scaled, priced_on, updated_at from holding";

    public async Task<IReadOnlyList<Holding>> ListAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken)
    {
        if (accountIds.Count == 0)
        {
            return [];
        }

        await using var connection = await database.OpenAsync(cancellationToken);
        var holdings = await connection.QueryAsync<Holding>(new CommandDefinition(
            $"{SelectHolding} where account_id in @Accounts order by name collate nocase",
            new { Accounts = GuidKeys.Of(accountIds) },
            cancellationToken: cancellationToken));
        return holdings.AsList();
    }

    public async Task<Holding?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Holding>(new CommandDefinition(
            $"{SelectHolding} where id = @id",
            new { id },
            cancellationToken: cancellationToken));
    }

    public Task SaveAsync(Holding holding, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            await connection.ExecuteAsync(
                """
                insert into holding (id, account_id, name, quantity_scaled, price_scaled, priced_on, updated_at)
                values (@Id, @AccountId, @Name, @QuantityScaled, @PriceScaled, @PricedOn, @UpdatedAt)
                on conflict (id) do update set
                    name = excluded.name,
                    quantity_scaled = excluded.quantity_scaled,
                    price_scaled = excluded.price_scaled,
                    priced_on = excluded.priced_on,
                    updated_at = excluded.updated_at
                where holding.account_id = excluded.account_id
                """,
                holding,
                transaction);
            await AuditTrail.AppendAsync(connection, transaction, holding.UpdatedAt, actor, "holding.saved", holding.Id.ToString());
        }, cancellationToken);

    public Task<bool> RemoveAsync(Guid accountId, Guid id, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var removed = await connection.ExecuteAsync(
                "delete from holding where id = @id and account_id = @accountId",
                new { id, accountId },
                transaction) == 1;
            if (removed)
            {
                await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "holding.removed", id.ToString());
            }

            return removed;
        }, cancellationToken);
}
