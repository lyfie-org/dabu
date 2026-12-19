using Dabu.Core.Jobs;
using Dapper;

namespace Dabu.Data.Jobs;

internal sealed class SqliteJobQueue(SqliteWriter writer, TimeProvider time) : IJobQueue
{
    public Task EnqueueAsync(string kind, string idempotencyKey, DateTimeOffset runAt, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            (connection, transaction) => connection.ExecuteAsync(
                """
                insert into job (id, kind, idempotency_key, run_at)
                values (@Id, @kind, @idempotencyKey, @runAt)
                on conflict (idempotency_key) do nothing
                """,
                new { Id = Guid.CreateVersion7(time.GetUtcNow()), kind, idempotencyKey, runAt },
                transaction),
            cancellationToken);

    public Task<Job?> ClaimAsync(string workerId, TimeSpan lease, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        return writer.WriteAsync(
            (connection, transaction) => connection.QuerySingleOrDefaultAsync<Job>(
                """
                update job
                set lease_owner = @workerId, lease_expires_at = @leaseUntil, attempts = attempts + 1
                where id = (
                    select id from job
                    where completed_at is null
                        and failed_at is null
                        and run_at <= @now
                        and (lease_expires_at is null or lease_expires_at <= @now)
                    order by run_at
                    limit 1)
                returning id, kind, idempotency_key, attempts
                """,
                new { workerId, now, leaseUntil = now + lease },
                transaction),
            cancellationToken);
    }

    public Task CompleteAsync(Guid id, CancellationToken cancellationToken) =>
        Finish(
            "update job set completed_at = @now, lease_owner = null, lease_expires_at = null where id = @id",
            new { id, now = time.GetUtcNow() },
            cancellationToken);

    public Task RetryAsync(Guid id, string error, DateTimeOffset runAt, CancellationToken cancellationToken) =>
        Finish(
            "update job set run_at = @runAt, last_error = @error, lease_owner = null, lease_expires_at = null where id = @id",
            new { id, error, runAt },
            cancellationToken);

    public Task FailAsync(Guid id, string error, CancellationToken cancellationToken) =>
        Finish(
            "update job set failed_at = @now, last_error = @error, lease_owner = null, lease_expires_at = null where id = @id",
            new { id, error, now = time.GetUtcNow() },
            cancellationToken);

    private Task Finish(string sql, object parameters, CancellationToken cancellationToken) =>
        writer.WriteAsync((connection, transaction) => connection.ExecuteAsync(sql, parameters, transaction), cancellationToken);
}
