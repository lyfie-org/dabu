using Dabu.Core.Users;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Dabu.Data.Users;

internal sealed class SqliteSignInThrottle(SqliteDatabase database, SqliteWriter writer, TimeProvider time) : ISignInThrottle
{
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    public const int FailuresPerUser = 5;
    public const int FailuresPerAddress = 20;

    public async Task<TimeSpan?> RetryAfterAsync(string userName, string? address, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        await using var connection = await database.OpenAsync(cancellationToken);
        var byUser = await LimitingFailureAsync(connection, "user_name", userName, FailuresPerUser, now, cancellationToken);
        var byAddress = address is null
            ? null
            : await LimitingFailureAsync(connection, "address", address, FailuresPerAddress, now, cancellationToken);

        var blockedUntil = new[] { byUser, byAddress }.Max();
        return blockedUntil is { } until ? until + Window - now : null;
    }

    public Task RecordFailureAsync(string userName, string? address, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        return writer.WriteAsync(
            (connection, transaction) => connection.ExecuteAsync(
                "insert into sign_in_failure (id, user_name, address, failed_at) values (@Id, @userName, @address, @now)",
                new { Id = Guid.CreateVersion7(now), userName, address, now },
                transaction),
            cancellationToken);
    }

    public Task ClearAsync(string userName, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            (connection, transaction) => connection.ExecuteAsync(
                "delete from sign_in_failure where user_name = @userName",
                new { userName },
                transaction),
            cancellationToken);

    private static Task<DateTimeOffset?> LimitingFailureAsync(
        SqliteConnection connection,
        string column,
        string value,
        int limit,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        connection.QuerySingleOrDefaultAsync<DateTimeOffset?>(new CommandDefinition(
            $"""
            select failed_at from sign_in_failure
            where {column} = @value and failed_at > @since
            order by failed_at desc
            limit 1 offset @offset
            """,
            new { value, since = now - Window, offset = limit - 1 },
            cancellationToken: cancellationToken));
}
