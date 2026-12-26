using System.Text.Json;
using Dabu.Core.Audit;
using Dabu.Core.Ledger;
using Dabu.Data.Audit;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Dabu.Data.Ledger;

internal sealed class SqliteEntryStore(SqliteDatabase database, SqliteWriter writer, TimeProvider time) : IEntryStore
{
    public Task<EntryWriteOutcome> CreateAsync(Entry entry, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var existingHousehold = await connection.QuerySingleOrDefaultAsync<Guid?>(
                "select household_id from entry where id = @Id",
                new { entry.Id },
                transaction);
            if (existingHousehold is { } household)
            {
                return household == entry.HouseholdId ? EntryWriteOutcome.AlreadyExists : EntryWriteOutcome.IdTaken;
            }

            await LedgerRows.InsertAsync(connection, transaction, entry);
            await AuditTrail.AppendAsync(connection, transaction, entry.CreatedAt, actor, "entry.created", entry.Id.ToString());
            return EntryWriteOutcome.Created;
        }, cancellationToken);

    public async Task<Entry?> FindAsync(Guid householdId, Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        return await LedgerRows.FindAsync(connection, null, householdId, id);
    }

    public async Task<IReadOnlyList<Entry>> ListForAccountAsync(
        Guid accountId,
        EntryFilter filter,
        EntryCursor? before,
        int limit,
        CancellationToken cancellationToken)
    {
        var conditions = new List<string>();
        if (before is not null)
        {
            conditions.Add("and (posting.booked_on, posting.entry_id) < (@BookedOn, @EntryId)");
        }

        if (filter.From is not null)
        {
            conditions.Add("and posting.booked_on >= @From");
        }

        if (filter.To is not null)
        {
            conditions.Add("and posting.booked_on <= @To");
        }

        if (filter.CategoryIds.Count > 0)
        {
            conditions.Add("and exists (select 1 from posting other where other.entry_id = posting.entry_id and other.category_id in @CategoryIds)");
        }

        if (filter.UncategorizedOnly)
        {
            conditions.Add("and exists (select 1 from posting other where other.entry_id = posting.entry_id and other.kind = 'uncategorized')");
        }

        var filters = string.Join(' ', conditions);
        await using var connection = await database.OpenAsync(cancellationToken);
        return await LedgerRows.LoadAsync(
            connection,
            null,
            $"""
            select entry.id, entry.household_id, entry.booked_on, entry.payee, entry.memo, entry.revision,
                entry.created_by, entry.created_at, entry.updated_at
            from posting
            join entry on entry.id = posting.entry_id
            where posting.account_id = @accountId {filters}
            order by posting.booked_on desc, posting.entry_id desc
            limit @limit
            """,
            new
            {
                accountId,
                before?.BookedOn,
                before?.EntryId,
                filter.From,
                filter.To,
                CategoryIds = GuidKeys.Of(filter.CategoryIds),
                limit,
            });
    }

    public async Task<SearchPage> SearchAsync(
        Guid householdId,
        string matchQuery,
        IReadOnlyCollection<Guid> visibleAccountIds,
        long? before,
        int limit,
        CancellationToken cancellationToken)
    {
        var beforeCondition = before is null ? "" : "and entry_search.rowid < @before";
        await using var connection = await database.OpenAsync(cancellationToken);
        var hits = (await connection.QueryAsync<SearchHit>(new CommandDefinition(
            $"""
            select entry.id, entry_search.rowid as search_rowid
            from entry_search
            join entry on entry.search_rowid = entry_search.rowid
            where entry_search match @Match {beforeCondition}
                and not exists (
                    select 1 from posting
                    where posting.entry_id = entry.id and posting.account_id is not null and posting.account_id not in @Visible)
            order by entry_search.rowid desc
            limit @limit
            """,
            new
            {
                Match = $"household : {SearchRows.HouseholdToken(householdId)} AND ({matchQuery})",
                before,
                Visible = GuidKeys.Of(visibleAccountIds),
                limit,
            },
            cancellationToken: cancellationToken))).AsList();
        if (hits.Count == 0)
        {
            return new SearchPage([], null);
        }

        var entries = (await LedgerRows.LoadAsync(
                connection,
                null,
                "select id, household_id, booked_on, payee, memo, revision, created_by, created_at, updated_at from entry where id in @Ids",
                new { Ids = GuidKeys.Of(hits.Select(hit => hit.Id)) }))
            .ToDictionary(entry => entry.Id);
        return new SearchPage(
            hits.Select(hit => entries[hit.Id]).ToList(),
            hits.Count == limit ? hits[^1].SearchRowid : null);
    }

    public async Task<int> IndexUnsearchableAsync(CancellationToken cancellationToken)
    {
        var indexed = 0;
        while (true)
        {
            var batch = await writer.WriteAsync(async (connection, transaction) =>
            {
                var entries = await LedgerRows.LoadAsync(
                    connection,
                    transaction,
                    "select id, household_id, booked_on, payee, memo, revision, created_by, created_at, updated_at from entry where search_rowid is null limit 500",
                    new { });
                foreach (var entry in entries)
                {
                    await SearchRows.IndexAsync(connection, transaction, entry);
                }

                return entries.Count;
            }, cancellationToken);
            indexed += batch;
            if (batch == 0)
            {
                return indexed;
            }
        }
    }

    public async Task<int> CountAccountPostingsAfterAsync(Guid accountId, DateOnly? after, CancellationToken cancellationToken)
    {
        var month = after is { } day ? day.Year * 100 + day.Month : 0;
        var nextMonth = after is { } date ? new DateOnly(date.Year, date.Month, 1).AddMonths(1) : DateOnly.MinValue;
        await using var connection = await database.OpenAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            select
                coalesce((
                    select sum(postings) from posting_month
                    where target_id = @accountId and target_kind = 'account' and month > @month), 0)
                + coalesce((
                    select count(*) from posting
                    where account_id = @accountId and booked_on > @after and booked_on < @nextMonth), 0)
            """,
            new { accountId, month, after = after ?? DateOnly.MinValue, nextMonth },
            cancellationToken: cancellationToken));
    }

    public async Task<long> BalanceThroughAsync(Guid accountId, EntryCursor through, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            """
            select
                coalesce((
                    select sum(minor_units) from posting_month
                    where target_id = @accountId and target_kind = 'account' and month < @Month), 0)
                + coalesce((
                    select sum(minor_units) from posting
                    where account_id = @accountId
                        and booked_on >= @MonthStart
                        and (booked_on, entry_id) <= (@BookedOn, @EntryId)), 0)
            """,
            new
            {
                accountId,
                Month = through.BookedOn.Year * 100 + through.BookedOn.Month,
                MonthStart = new DateOnly(through.BookedOn.Year, through.BookedOn.Month, 1),
                through.BookedOn,
                through.EntryId,
            },
            cancellationToken: cancellationToken));
    }

    public Task<EntryWriteOutcome> UpdateAsync(Entry entry, int expectedRevision, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var existing = await LedgerRows.FindAsync(connection, transaction, entry.HouseholdId, entry.Id);
            if (existing is null)
            {
                return EntryWriteOutcome.NotFound;
            }

            if (existing.Revision != expectedRevision)
            {
                return EntryWriteOutcome.Stale;
            }

            await RecordRevisionAsync(connection, transaction, existing, "updated", actor);
            await LedgerRows.RemoveAsync(connection, transaction, existing);
            await LedgerRows.InsertAsync(connection, transaction, entry with
            {
                Revision = existing.Revision + 1,
                CreatedBy = existing.CreatedBy,
                CreatedAt = existing.CreatedAt,
            });
            await AuditTrail.AppendAsync(connection, transaction, entry.UpdatedAt, actor, "entry.updated", entry.Id.ToString());
            return EntryWriteOutcome.Updated;
        }, cancellationToken);

    public Task<EntryWriteOutcome> DeleteAsync(Guid householdId, Guid id, int expectedRevision, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var existing = await LedgerRows.FindAsync(connection, transaction, householdId, id);
            if (existing is null)
            {
                return EntryWriteOutcome.NotFound;
            }

            if (existing.Revision != expectedRevision)
            {
                return EntryWriteOutcome.Stale;
            }

            await RecordRevisionAsync(connection, transaction, existing, "deleted", actor);
            await LedgerRows.RemoveAsync(connection, transaction, existing);
            await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "entry.deleted", id.ToString());
            return EntryWriteOutcome.Deleted;
        }, cancellationToken);

    public async Task<IReadOnlyList<EntryRevision>> RevisionsAsync(Guid householdId, Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var revisions = await connection.QueryAsync<EntryRevision>(new CommandDefinition(
            """
            select revision, change, recorded_at, recorded_by, snapshot
            from entry_revision
            where household_id = @householdId and entry_id = @id
            order by revision
            """,
            new { householdId, id },
            cancellationToken: cancellationToken));
        return revisions.AsList();
    }

    public async Task<IReadOnlyList<MonthTotal>> MonthTotalsAsync(Guid householdId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var totals = await connection.QueryAsync<MonthTotal>(new CommandDefinition(
            """
            select target_kind, target_id, currency, month, minor_units, postings
            from posting_month
            where household_id = @householdId
            order by target_kind, target_id, currency, month
            """,
            new { householdId },
            cancellationToken: cancellationToken));
        return totals.AsList();
    }

    public Task RebuildMonthTotalsAsync(Guid householdId, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            (connection, transaction) => connection.ExecuteAsync(
                """
                delete from posting_month where household_id = @householdId;
                insert into posting_month (household_id, target_kind, target_id, currency, month, minor_units, postings)
                select household_id, kind, coalesce(account_id, category_id, zeroblob(16)), currency,
                    cast(substr(booked_on, 1, 4) || substr(booked_on, 6, 2) as integer), sum(minor_units), count(*)
                from posting
                where household_id = @householdId
                group by 1, 2, 3, 4, 5;
                """,
                new { householdId },
                transaction),
            cancellationToken);

    private sealed record SearchHit(Guid Id, long SearchRowid);

    private Task RecordRevisionAsync(SqliteConnection connection, SqliteTransaction transaction, Entry existing, string change, Actor actor) =>
        connection.ExecuteAsync(
            """
            insert into entry_revision (id, entry_id, household_id, revision, change, recorded_at, recorded_by, snapshot)
            values (@Id, @EntryId, @HouseholdId, @Revision, @Change, @RecordedAt, @RecordedBy, @Snapshot)
            """,
            new
            {
                Id = Guid.CreateVersion7(time.GetUtcNow()),
                EntryId = existing.Id,
                existing.HouseholdId,
                existing.Revision,
                Change = change,
                RecordedAt = time.GetUtcNow(),
                RecordedBy = actor.UserId,
                Snapshot = JsonSerializer.Serialize(existing, JsonSerializerOptions.Web),
            },
            transaction);
}
