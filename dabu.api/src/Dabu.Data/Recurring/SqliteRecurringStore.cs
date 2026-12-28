using Dabu.Core.Audit;
using Dabu.Core.Recurring;
using Dabu.Data.Audit;
using Dapper;

namespace Dabu.Data.Recurring;

internal sealed class SqliteRecurringStore(SqliteDatabase database, SqliteWriter writer, TimeProvider time) : IRecurringStore
{
    private const string SelectItem =
        """
        select id, household_id, account_id, name, payee_key, category_id, amount, currency, cadence, first_due, tolerance_percent, created_at
        from recurring_item
        """;

    public async Task<IReadOnlyList<RecurringItem>> ListAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken)
    {
        if (accountIds.Count == 0)
        {
            return [];
        }

        await using var connection = await database.OpenAsync(cancellationToken);
        var items = await connection.QueryAsync<ItemRecord>(new CommandDefinition(
            $"{SelectItem} where account_id in @accountIds order by name collate nocase",
            new { accountIds = GuidKeys.Of(accountIds) },
            cancellationToken: cancellationToken));
        return items.Select(item => item.ToItem()).ToList();
    }

    public async Task<RecurringItem?> FindAsync(Guid householdId, Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var item = await connection.QuerySingleOrDefaultAsync<ItemRecord>(new CommandDefinition(
            $"{SelectItem} where household_id = @householdId and id = @id",
            new { householdId, id },
            cancellationToken: cancellationToken));
        return item?.ToItem();
    }

    public Task SaveAsync(RecurringItem item, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            await connection.ExecuteAsync(
                """
                insert into recurring_item (id, household_id, account_id, name, payee_key, category_id, amount, currency, cadence, first_due,
                    tolerance_percent, created_at)
                values (@Id, @HouseholdId, @AccountId, @Name, @PayeeKey, @CategoryId, @Amount, @Currency, @Cadence, @FirstDue,
                    @TolerancePercent, @CreatedAt)
                on conflict (id) do update set
                    name = excluded.name,
                    category_id = excluded.category_id,
                    amount = excluded.amount,
                    cadence = excluded.cadence,
                    first_due = excluded.first_due,
                    tolerance_percent = excluded.tolerance_percent
                where recurring_item.household_id = excluded.household_id
                """,
                new
                {
                    item.Id,
                    item.HouseholdId,
                    item.AccountId,
                    item.Name,
                    item.PayeeKey,
                    item.CategoryId,
                    item.Amount,
                    item.Currency,
                    Cadence = item.Cadence.ToString().ToLowerInvariant(),
                    item.FirstDue,
                    item.TolerancePercent,
                    item.CreatedAt,
                },
                transaction);
            await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "recurring.saved", item.Id.ToString());
        }, cancellationToken);

    public Task<bool> RemoveAsync(Guid householdId, Guid id, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var removed = await connection.ExecuteAsync(
                "delete from recurring_item where household_id = @householdId and id = @id",
                new { householdId, id },
                transaction) == 1;
            if (removed)
            {
                await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "recurring.removed", id.ToString());
            }

            return removed;
        }, cancellationToken);

    public Task DismissAsync(Guid householdId, Guid accountId, string payeeKey, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            await connection.ExecuteAsync(
                """
                insert into recurring_dismissed (household_id, account_id, payee_key) values (@householdId, @accountId, @payeeKey)
                on conflict (account_id, payee_key) do nothing
                """,
                new { householdId, accountId, payeeKey },
                transaction);
            await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "recurring.dismissed", payeeKey);
        }, cancellationToken);

    public async Task<IReadOnlySet<(Guid AccountId, string PayeeKey)>> DismissedAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken)
    {
        if (accountIds.Count == 0)
        {
            return new HashSet<(Guid, string)>();
        }

        await using var connection = await database.OpenAsync(cancellationToken);
        var dismissed = await connection.QueryAsync<DismissedRecord>(new CommandDefinition(
            "select account_id, payee_key from recurring_dismissed where account_id in @accountIds",
            new { accountIds = GuidKeys.Of(accountIds) },
            cancellationToken: cancellationToken));
        return dismissed.Select(record => (record.AccountId, record.PayeeKey)).ToHashSet();
    }

    public async Task<IReadOnlyList<Charge>> ChargesAsync(IReadOnlyCollection<Guid> accountIds, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        if (accountIds.Count == 0)
        {
            return [];
        }

        await using var connection = await database.OpenAsync(cancellationToken);
        var charges = await connection.QueryAsync<ChargeRecord>(new CommandDefinition(
            """
            select entry.id as entry_id, posting.account_id, entry.booked_on, entry.payee, posting.minor_units as amount, posting.currency,
                exists (
                    select 1 from posting other
                    where other.entry_id = posting.entry_id and other.account_id is not null and other.account_id <> posting.account_id) as transfer
            from posting join entry on entry.id = posting.entry_id
            where posting.account_id in @accountIds and posting.booked_on between @from and @to
            """,
            new { accountIds = GuidKeys.Of(accountIds), from, to },
            cancellationToken: cancellationToken));
        return charges.Select(charge => new Charge(charge.EntryId, charge.AccountId, charge.BookedOn, charge.Payee, charge.Amount, charge.Currency, charge.Transfer == 1)).ToList();
    }

    private sealed record DismissedRecord(Guid AccountId, string PayeeKey);

    private sealed record ChargeRecord(Guid EntryId, Guid AccountId, DateOnly BookedOn, string? Payee, long Amount, string Currency, long Transfer);

    private sealed record ItemRecord(
        Guid Id,
        Guid HouseholdId,
        Guid AccountId,
        string Name,
        string PayeeKey,
        Guid? CategoryId,
        long Amount,
        string Currency,
        string Cadence,
        DateOnly FirstDue,
        long TolerancePercent,
        DateTimeOffset CreatedAt)
    {
        public RecurringItem ToItem() =>
            new(
                Id,
                HouseholdId,
                AccountId,
                Name,
                PayeeKey,
                CategoryId,
                Amount,
                Currency,
                Enum.Parse<Cadence>(Cadence, ignoreCase: true),
                FirstDue,
                (int)TolerancePercent,
                CreatedAt);
    }
}
