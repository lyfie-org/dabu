using Dabu.Core.Audit;
using Dabu.Core.Security;
using Dabu.Data.Audit;
using Dapper;

namespace Dabu.Data.Security;

internal sealed class SqliteExternalLoginStore(SqliteDatabase database, SqliteWriter writer, TimeProvider time) : IExternalLoginStore
{
    public async Task<Guid?> FindUserAsync(string issuer, string subject, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(
            """
            select external_login.user_id
            from external_login
            join app_user on app_user.id = external_login.user_id
            where issuer = @issuer and subject = @subject and app_user.disabled_at is null
            """,
            new { issuer, subject },
            cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<ExternalLogin>> ListAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var logins = await connection.QueryAsync<ExternalLogin>(new CommandDefinition(
            "select issuer, subject, user_id, created_at from external_login where user_id = @userId",
            new { userId },
            cancellationToken: cancellationToken));
        return logins.AsList();
    }

    public Task<bool> TryLinkAsync(ExternalLogin login, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var linked = await connection.ExecuteAsync(
                """
                insert into external_login (issuer, subject, user_id, created_at)
                values (@Issuer, @Subject, @UserId, @CreatedAt)
                on conflict (issuer, subject) do nothing
                """,
                login,
                transaction) == 1;
            if (linked)
            {
                await AuditTrail.AppendAsync(connection, transaction, login.CreatedAt, actor, "external_login.linked", login.Issuer);
            }

            return linked;
        }, cancellationToken);

    public Task<bool> UnlinkAllAsync(Guid userId, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var removed = await connection.ExecuteAsync(
                "delete from external_login where user_id = @userId",
                new { userId },
                transaction) > 0;
            if (removed)
            {
                await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "external_login.unlinked");
            }

            return removed;
        }, cancellationToken);
}
