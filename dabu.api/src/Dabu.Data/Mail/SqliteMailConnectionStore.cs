using Dabu.Core.Audit;
using Dabu.Core.Mail;
using Dabu.Data.Audit;
using Dabu.Data.Storage;
using Dapper;

namespace Dabu.Data.Mail;

internal sealed class SqliteMailConnectionStore(SqliteDatabase database, SqliteWriter writer, SecretBox secrets, TimeProvider time) : IMailConnectionStore
{
    private const string SelectConnection =
        """
        select id, household_id, user_id, host, port, security, user_name, folder, uid_validity, last_uid, last_checked_at, last_error,
            alerts_found, created_at
        from mail_connection
        """;

    public async Task<MailConnection?> FindForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var record = await connection.QuerySingleOrDefaultAsync<ConnectionRecord>(new CommandDefinition(
            $"{SelectConnection} where user_id = @userId",
            new { userId },
            cancellationToken: cancellationToken));
        return record?.ToConnection();
    }

    public async Task<IReadOnlyList<MailConnection>> ListAsync(CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var records = await connection.QueryAsync<ConnectionRecord>(new CommandDefinition(SelectConnection, cancellationToken: cancellationToken));
        return records.Select(record => record.ToConnection()).ToList();
    }

    public Task SaveAsync(MailConnection mail, string? password, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var parameters = new
            {
                mail.Id,
                mail.HouseholdId,
                mail.UserId,
                mail.Host,
                mail.Port,
                Security = mail.Security.ToString().ToLowerInvariant(),
                mail.UserName,
                mail.Folder,
                Password = password is null ? null : secrets.Seal(password, mail.Id),
                mail.CreatedAt,
            };
            var sameMailbox =
                """
                case when mail_connection.host = @Host and mail_connection.user_name = @UserName and mail_connection.folder = @Folder
                """;
            await connection.ExecuteAsync(
                password is null
                    ? $"""
                      update mail_connection set
                          uid_validity = {sameMailbox} then uid_validity end,
                          last_uid = {sameMailbox} then last_uid else 0 end,
                          host = @Host,
                          port = @Port,
                          security = @Security,
                          user_name = @UserName,
                          folder = @Folder,
                          last_error = null
                      where user_id = @UserId
                      """
                    : $"""
                      insert into mail_connection (id, household_id, user_id, host, port, security, user_name, password, folder, created_at)
                      values (@Id, @HouseholdId, @UserId, @Host, @Port, @Security, @UserName, @Password, @Folder, @CreatedAt)
                      on conflict (user_id) do update set
                          uid_validity = {sameMailbox} then mail_connection.uid_validity end,
                          last_uid = {sameMailbox} then mail_connection.last_uid else 0 end,
                          host = excluded.host,
                          port = excluded.port,
                          security = excluded.security,
                          user_name = excluded.user_name,
                          password = excluded.password,
                          folder = excluded.folder,
                          last_error = null
                      """,
                parameters,
                transaction);
            await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "mail.saved", mail.UserId.ToString());
        }, cancellationToken);

    public async Task<string> PasswordAsync(Guid connectionId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var sealedPassword = await connection.QuerySingleAsync<byte[]>(new CommandDefinition(
            "select password from mail_connection where id = @connectionId",
            new { connectionId },
            cancellationToken: cancellationToken));
        return secrets.Open(sealedPassword, connectionId);
    }

    public Task RecordCheckAsync(Guid connectionId, MailCheck check, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            (connection, transaction) => connection.ExecuteAsync(
                """
                update mail_connection set
                    uid_validity = @UidValidity,
                    last_uid = @LastUid,
                    last_checked_at = @CheckedAt,
                    last_error = @Error,
                    alerts_found = alerts_found + @AlertsFound
                where id = @connectionId
                """,
                new { connectionId, check.UidValidity, check.LastUid, check.CheckedAt, check.Error, check.AlertsFound },
                transaction),
            cancellationToken);

    public Task<bool> RemoveAsync(Guid userId, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var removed = await connection.ExecuteAsync("delete from mail_connection where user_id = @userId", new { userId }, transaction) == 1;
            if (removed)
            {
                await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "mail.removed", userId.ToString());
            }

            return removed;
        }, cancellationToken);

    private sealed record ConnectionRecord(
        Guid Id,
        Guid HouseholdId,
        Guid UserId,
        string Host,
        long Port,
        string Security,
        string UserName,
        string Folder,
        long? UidValidity,
        long LastUid,
        DateTimeOffset? LastCheckedAt,
        string? LastError,
        long AlertsFound,
        DateTimeOffset CreatedAt)
    {
        public MailConnection ToConnection() =>
            new(
                Id,
                HouseholdId,
                UserId,
                Host,
                (int)Port,
                Enum.Parse<MailSecurity>(Security, ignoreCase: true),
                UserName,
                Folder,
                UidValidity,
                LastUid,
                LastCheckedAt,
                LastError,
                (int)AlertsFound,
                CreatedAt);
    }
}
