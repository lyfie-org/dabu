using Dabu.Core.Ledger;
using Dabu.Core.Money;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Dabu.Data.Ledger;

internal static class SearchRows
{
    private const int DayShift = 24;

    public static string HouseholdToken(Guid householdId) => $"h{Convert.ToHexStringLower(householdId.ToByteArray(bigEndian: true))}";

    public static async Task IndexAsync(SqliteConnection connection, SqliteTransaction transaction, Entry entry)
    {
        var dayStart = (long)entry.BookedOn.DayNumber << DayShift;
        var rowid = await connection.ExecuteScalarAsync<long>(
            "select coalesce(max(rowid), @dayStart) + 1 from entry_search where rowid > @dayStart and rowid < @nextDayStart",
            new { dayStart, nextDayStart = dayStart + (1L << DayShift) },
            transaction);

        await connection.ExecuteAsync(
            """
            insert into entry_search (rowid, household, payee, memo, tags, amounts)
            values (@rowid, @Household, @Payee, @Memo, @Tags, @Amounts)
            """,
            new
            {
                rowid,
                Household = HouseholdToken(entry.HouseholdId),
                Payee = entry.Payee ?? "",
                Memo = entry.Memo ?? "",
                Tags = string.Join(' ', entry.Tags),
                Amounts = Amounts(entry),
            },
            transaction);
        await connection.ExecuteAsync("update entry set search_rowid = @rowid where id = @Id", new { rowid, entry.Id }, transaction);
    }

    public static Task UnindexAsync(SqliteConnection connection, SqliteTransaction transaction, Guid entryId) =>
        connection.ExecuteAsync(
            "delete from entry_search where rowid = (select search_rowid from entry where id = @entryId)",
            new { entryId },
            transaction);

    private static string Amounts(Entry entry) => string.Join(' ', entry.Postings
        .Where(posting => posting.Kind == PostingKind.Account)
        .Select(posting => MinorUnits.Format(Math.Abs(posting.MinorUnits), Currencies.Find(posting.Currency)))
        .Distinct());
}
