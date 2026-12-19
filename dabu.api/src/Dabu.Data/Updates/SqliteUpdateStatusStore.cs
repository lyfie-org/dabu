using Dabu.Core.Updates;
using Dapper;

namespace Dabu.Data.Updates;

internal sealed class SqliteUpdateStatusStore(SqliteDatabase database, SqliteWriter writer) : IUpdateStatusStore
{
    public async Task<UpdateStatus?> GetAsync(CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<UpdateStatus>(new CommandDefinition(
            "select latest_version, etag, checked_at from update_status where id = 1",
            cancellationToken: cancellationToken));
    }

    public Task SaveAsync(UpdateStatus status, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            (connection, transaction) => connection.ExecuteAsync(
                """
                insert into update_status (id, latest_version, etag, checked_at)
                values (1, @LatestVersion, @ETag, @CheckedAt)
                on conflict (id) do update set
                    latest_version = excluded.latest_version,
                    etag = excluded.etag,
                    checked_at = excluded.checked_at
                """,
                status,
                transaction),
            cancellationToken);
}
