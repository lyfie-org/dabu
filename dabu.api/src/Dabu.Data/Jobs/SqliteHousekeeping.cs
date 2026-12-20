using Dabu.Core.Jobs;
using Dabu.Data.Users;
using Dapper;

namespace Dabu.Data.Jobs;

internal sealed class SqliteHousekeeping(SqliteWriter writer, TimeProvider time) : IHousekeeping
{
    private static readonly TimeSpan JobRetention = TimeSpan.FromDays(30);

    public Task RemoveExpiredAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        return writer.WriteAsync(
            (connection, transaction) => connection.ExecuteAsync(
                """
                delete from session where expires_at <= @now;
                delete from auth_challenge where expires_at <= @now;
                delete from sign_in_failure where failed_at <= @failuresBefore;
                delete from job where coalesce(completed_at, failed_at) <= @jobsBefore;
                """,
                new { now, failuresBefore = now - SqliteSignInThrottle.Window, jobsBefore = now - JobRetention },
                transaction),
            cancellationToken);
    }
}
