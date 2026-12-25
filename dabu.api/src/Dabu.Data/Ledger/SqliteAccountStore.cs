using Dabu.Core.Audit;
using Dabu.Core.Ledger;
using Dabu.Data.Audit;
using Dapper;

namespace Dabu.Data.Ledger;

internal sealed class SqliteAccountStore(SqliteDatabase database, SqliteWriter writer, TimeProvider time) : IAccountStore
{
    private const string SelectAccount =
        "select id, household_id, owner_id, name, kind, currency, created_at, closed_at from account";

    public async Task<IReadOnlyList<Account>> ListVisibleAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var accounts = await connection.QueryAsync<Account>(new CommandDefinition(
            $"""
            {SelectAccount}
            where owner_id = @userId
                or exists (select 1 from account_share where account_share.account_id = account.id and account_share.user_id = @userId)
            order by closed_at is not null, name collate nocase
            """,
            new { userId },
            cancellationToken: cancellationToken));
        return accounts.AsList();
    }

    public async Task<Account?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Account>(new CommandDefinition(
            $"{SelectAccount} where id = @id",
            new { id },
            cancellationToken: cancellationToken));
    }

    public Task<EntryWriteOutcome> CreateAsync(Account account, Entry? opening, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var existingHousehold = await connection.QuerySingleOrDefaultAsync<Guid?>(
                "select household_id from account where id = @Id",
                new { account.Id },
                transaction);
            if (existingHousehold is { } household)
            {
                return household == account.HouseholdId ? EntryWriteOutcome.AlreadyExists : EntryWriteOutcome.IdTaken;
            }

            await connection.ExecuteAsync(
                """
                insert into account (id, household_id, owner_id, name, kind, currency, created_at)
                values (@Id, @HouseholdId, @OwnerId, @Name, @Kind, @Currency, @CreatedAt)
                """,
                new
                {
                    account.Id,
                    account.HouseholdId,
                    account.OwnerId,
                    account.Name,
                    Kind = account.Kind.ToString().ToLowerInvariant(),
                    account.Currency,
                    account.CreatedAt,
                },
                transaction);
            if (opening is not null)
            {
                await LedgerRows.InsertAsync(connection, transaction, opening);
            }

            await AuditTrail.AppendAsync(connection, transaction, account.CreatedAt, actor, "account.created", account.Id.ToString());
            return EntryWriteOutcome.Created;
        }, cancellationToken);

    public Task UpdateAsync(Guid id, string name, bool closed, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var now = time.GetUtcNow();
            await connection.ExecuteAsync(
                """
                update account set
                    name = @name,
                    closed_at = case when @closed then coalesce(closed_at, @now) else null end
                where id = @id
                """,
                new { id, name, closed, now },
                transaction);
            await AuditTrail.AppendAsync(connection, transaction, now, actor, "account.updated", id.ToString());
        }, cancellationToken);

    public async Task<IReadOnlyList<AccountBalance>> BalancesAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken)
    {
        if (accountIds.Count == 0)
        {
            return [];
        }

        await using var connection = await database.OpenAsync(cancellationToken);
        var totals = await connection.QueryAsync<AccountTotal>(new CommandDefinition(
            """
            select target_id as account_id, currency, sum(minor_units) as minor_units
            from posting_month
            where target_kind = 'account' and target_id in @accountIds
            group by target_id, currency
            """,
            new { accountIds = GuidKeys.Of(accountIds) },
            cancellationToken: cancellationToken));
        return totals.Select(total => new AccountBalance(total.AccountId, total.Currency, total.MinorUnits)).ToList();
    }

    public async Task<IReadOnlyList<Guid>> SharedWithAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var users = await connection.QueryAsync<Guid>(new CommandDefinition(
            "select user_id from account_share where account_id = @accountId",
            new { accountId },
            cancellationToken: cancellationToken));
        return users.AsList();
    }

    public Task ShareAsync(Guid accountId, Guid userId, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            await connection.ExecuteAsync(
                "insert into account_share (account_id, user_id) values (@accountId, @userId) on conflict do nothing",
                new { accountId, userId },
                transaction);
            await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "account.shared", accountId.ToString());
        }, cancellationToken);

    public Task UnshareAsync(Guid accountId, Guid userId, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            await connection.ExecuteAsync(
                "delete from account_share where account_id = @accountId and user_id = @userId",
                new { accountId, userId },
                transaction);
            await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "account.unshared", accountId.ToString());
        }, cancellationToken);

    private sealed class AccountTotal
    {
        public Guid AccountId { get; init; }

        public string Currency { get; init; } = "";

        public long MinorUnits { get; init; }
    }
}
