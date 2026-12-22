using Dabu.Core.Ledger;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Dabu.Data.Ledger;

internal static class LedgerRows
{
    private const string SelectEntry =
        "select id, household_id, booked_on, payee, memo, revision, created_by, created_at, updated_at from entry";

    public static async Task InsertAsync(SqliteConnection connection, SqliteTransaction transaction, Entry entry)
    {
        await connection.ExecuteAsync(
            """
            insert into entry (id, household_id, booked_on, payee, memo, revision, created_by, created_at, updated_at)
            values (@Id, @HouseholdId, @BookedOn, @Payee, @Memo, @Revision, @CreatedBy, @CreatedAt, @UpdatedAt)
            """,
            entry,
            transaction);

        await connection.ExecuteAsync(
            """
            insert into posting (id, entry_id, household_id, booked_on, kind, account_id, category_id, minor_units, currency)
            values (@Id, @EntryId, @HouseholdId, @BookedOn, @Kind, @AccountId, @CategoryId, @MinorUnits, @Currency)
            """,
            entry.Postings.Select(posting => new
            {
                posting.Id,
                EntryId = entry.Id,
                entry.HouseholdId,
                entry.BookedOn,
                Kind = KindColumn(posting.Kind),
                posting.AccountId,
                posting.CategoryId,
                posting.MinorUnits,
                posting.Currency,
            }),
            transaction);

        await TagAsync(connection, transaction, entry);
        await AdjustMonthTotalsAsync(connection, transaction, entry, 1);
        await SearchRows.IndexAsync(connection, transaction, entry);
    }

    public static async Task RemoveAsync(SqliteConnection connection, SqliteTransaction transaction, Entry entry)
    {
        await AdjustMonthTotalsAsync(connection, transaction, entry, -1);
        await SearchRows.UnindexAsync(connection, transaction, entry.Id);
        await connection.ExecuteAsync(
            """
            delete from entry_tag where entry_id = @Id;
            delete from posting where entry_id = @Id;
            delete from entry where id = @Id;
            """,
            new { entry.Id },
            transaction);
    }

    public static async Task<Entry?> FindAsync(SqliteConnection connection, SqliteTransaction? transaction, Guid householdId, Guid id)
    {
        var entries = await LoadAsync(connection, transaction, $"{SelectEntry} where household_id = @householdId and id = @id", new { householdId, id });
        return entries.SingleOrDefault();
    }

    public static async Task<IReadOnlyList<Entry>> LoadAsync(SqliteConnection connection, SqliteTransaction? transaction, string entrySql, object parameters)
    {
        var rows = (await connection.QueryAsync<EntryRow>(entrySql, parameters, transaction)).AsList();
        if (rows.Count == 0)
        {
            return [];
        }

        var ids = GuidKeys.Of(rows.Select(row => row.Id));
        var postings = (await connection.QueryAsync<PostingRow>(
                "select id, entry_id, kind, account_id, category_id, minor_units, currency from posting where entry_id in @ids",
                new { ids },
                transaction))
            .ToLookup(posting => posting.EntryId);
        var tags = (await connection.QueryAsync<TagRow>(
                "select entry_tag.entry_id, tag.name from entry_tag join tag on tag.id = entry_tag.tag_id where entry_tag.entry_id in @ids",
                new { ids },
                transaction))
            .ToLookup(tag => tag.EntryId);

        return rows
            .Select(row => new Entry(
                row.Id,
                row.HouseholdId,
                row.BookedOn,
                row.Payee,
                row.Memo,
                row.Revision,
                row.CreatedBy,
                row.CreatedAt,
                row.UpdatedAt,
                postings[row.Id].Select(posting => posting.ToPosting()).ToList(),
                tags[row.Id].Select(tag => tag.Name).Order(StringComparer.OrdinalIgnoreCase).ToList()))
            .ToList();
    }

    public static string KindColumn(PostingKind kind) => kind.ToString().ToLowerInvariant();

    private static async Task TagAsync(SqliteConnection connection, SqliteTransaction transaction, Entry entry)
    {
        foreach (var name in entry.Tags.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            await connection.ExecuteAsync(
                "insert into tag (id, household_id, name) values (@Id, @HouseholdId, @name) on conflict (household_id, name) do nothing",
                new { Id = Guid.CreateVersion7(entry.UpdatedAt), entry.HouseholdId, name },
                transaction);
            await connection.ExecuteAsync(
                """
                insert into entry_tag (entry_id, tag_id)
                select @EntryId, id from tag where household_id = @HouseholdId and name = @name
                """,
                new { EntryId = entry.Id, entry.HouseholdId, name },
                transaction);
        }
    }

    private static async Task AdjustMonthTotalsAsync(SqliteConnection connection, SqliteTransaction transaction, Entry entry, int sign)
    {
        var month = entry.BookedOn.Year * 100 + entry.BookedOn.Month;
        await connection.ExecuteAsync(
            """
            insert into posting_month (household_id, target_kind, target_id, currency, month, minor_units, postings)
            values (@HouseholdId, @TargetKind, @TargetId, @Currency, @Month, @MinorUnits, @Postings)
            on conflict (household_id, target_kind, target_id, currency, month) do update set
                minor_units = minor_units + excluded.minor_units,
                postings = postings + excluded.postings
            """,
            entry.Postings.Select(posting => new
            {
                entry.HouseholdId,
                TargetKind = KindColumn(posting.Kind),
                TargetId = posting.AccountId ?? posting.CategoryId ?? Guid.Empty,
                posting.Currency,
                Month = month,
                MinorUnits = sign * posting.MinorUnits,
                Postings = sign,
            }),
            transaction);
        await connection.ExecuteAsync(
            "delete from posting_month where household_id = @HouseholdId and postings = 0",
            new { entry.HouseholdId },
            transaction);
    }

    private sealed record EntryRow(
        Guid Id,
        Guid HouseholdId,
        DateOnly BookedOn,
        string? Payee,
        string? Memo,
        int Revision,
        Guid CreatedBy,
        DateTimeOffset CreatedAt,
        DateTimeOffset UpdatedAt);

    private sealed record PostingRow(Guid Id, Guid EntryId, string Kind, Guid? AccountId, Guid? CategoryId, long MinorUnits, string Currency)
    {
        public Posting ToPosting() =>
            new(Id, Enum.Parse<PostingKind>(Kind, ignoreCase: true), AccountId, CategoryId, MinorUnits, Currency);
    }

    private sealed record TagRow(Guid EntryId, string Name);
}
