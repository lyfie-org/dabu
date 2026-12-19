using Dabu.Core.Audit;

namespace Dabu.Data.Audit;

internal sealed class SqliteAuditLog(SqliteWriter writer, TimeProvider time) : IAuditLog
{
    public Task RecordAsync(Actor actor, string action, string? detail, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            (connection, transaction) => AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, action, detail),
            cancellationToken);
}
