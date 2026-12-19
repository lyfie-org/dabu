using Dabu.Core.Audit;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Dabu.Data.Audit;

internal static class AuditTrail
{
    public static Task AppendAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        DateTimeOffset occurredAt,
        Actor actor,
        string action,
        string? detail = null) =>
        connection.ExecuteAsync(
            """
            insert into audit_event (id, occurred_at, user_id, action, address, detail)
            values (@Id, @OccurredAt, @UserId, @Action, @Address, @Detail)
            """,
            new
            {
                Id = Guid.CreateVersion7(occurredAt),
                OccurredAt = occurredAt,
                actor.UserId,
                Action = action,
                actor.Address,
                Detail = detail,
            },
            transaction);
}
