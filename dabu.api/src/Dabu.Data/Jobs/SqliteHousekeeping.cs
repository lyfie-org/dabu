using Dabu.Core.Jobs;
using Dabu.Data.Storage;
using Dabu.Data.Users;
using Dapper;

namespace Dabu.Data.Jobs;

internal sealed class SqliteHousekeeping(SqliteWriter writer, BlobStore blobs, TimeProvider time) : IHousekeeping
{
    private static readonly TimeSpan JobRetention = TimeSpan.FromDays(30);
    private static readonly TimeSpan UnusedFileRetention = TimeSpan.FromDays(1);

    public Task RemoveExpiredAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        return writer.WriteAsync(
            async (connection, transaction) =>
            {
                await connection.ExecuteAsync(
                    """
                    delete from session where expires_at <= @now;
                    delete from auth_challenge where expires_at <= @now;
                    delete from sign_in_failure where failed_at <= @failuresBefore;
                    delete from job where coalesce(completed_at, failed_at) <= @jobsBefore;
                    """,
                    new { now, failuresBefore = now - SqliteSignInThrottle.Window, jobsBefore = now - JobRetention },
                    transaction);
                var unusedFiles = await connection.QueryAsync<string>(
                    """
                    delete from evidence_file
                    where uploaded_at <= @filesBefore
                        and not exists (
                            select 1 from import_batch
                            where import_batch.household_id = evidence_file.household_id and import_batch.file_sha256 = evidence_file.sha256)
                        and not exists (
                            select 1 from mail_alert
                            where mail_alert.household_id = evidence_file.household_id and mail_alert.file_sha256 = evidence_file.sha256)
                    returning sha256
                    """,
                    new { filesBefore = now - UnusedFileRetention },
                    transaction);
                var stillUsed = await connection.QueryAsync<string>(
                    "select sha256 from evidence_file where sha256 in @unusedFiles",
                    new { unusedFiles },
                    transaction);
                foreach (var sha256 in unusedFiles.Except(stillUsed).Distinct())
                {
                    blobs.Delete(sha256);
                }
            },
            cancellationToken);
    }
}
