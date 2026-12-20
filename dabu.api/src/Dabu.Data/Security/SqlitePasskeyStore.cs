using Dabu.Core.Audit;
using Dabu.Core.Security;
using Dabu.Data.Audit;
using Dapper;

namespace Dabu.Data.Security;

internal sealed class SqlitePasskeyStore(SqliteDatabase database, SqliteWriter writer, TimeProvider time) : IPasskeyStore
{
    private const string SelectPasskey = "select id, user_id, public_key, sign_count, name, created_at, last_used_at from passkey";

    public async Task<IReadOnlyList<Passkey>> ListAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var passkeys = await connection.QueryAsync<Passkey>(new CommandDefinition(
            $"{SelectPasskey} where user_id = @userId order by created_at",
            new { userId },
            cancellationToken: cancellationToken));
        return passkeys.AsList();
    }

    public async Task<Passkey?> FindAsync(byte[] id, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Passkey>(new CommandDefinition(
            $"{SelectPasskey} where id = @id",
            new { id },
            cancellationToken: cancellationToken));
    }

    public async Task<bool> ExistsAsync(byte[] id, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            "select exists (select 1 from passkey where id = @id)",
            new { id },
            cancellationToken: cancellationToken));
    }

    public Task AddAsync(Passkey passkey, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            await connection.ExecuteAsync(
                """
                insert into passkey (id, user_id, public_key, sign_count, name, created_at)
                values (@Id, @UserId, @PublicKey, @SignCount, @Name, @CreatedAt)
                """,
                passkey,
                transaction);
            await AuditTrail.AppendAsync(connection, transaction, passkey.CreatedAt, actor, "passkey.added", passkey.Name);
        }, cancellationToken);

    public Task RecordUseAsync(byte[] id, long signCount, DateTimeOffset usedAt, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            (connection, transaction) => connection.ExecuteAsync(
                "update passkey set sign_count = @signCount, last_used_at = @usedAt where id = @id",
                new { id, signCount, usedAt },
                transaction),
            cancellationToken);

    public Task<bool> RemoveAsync(Guid userId, byte[] id, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var removed = await connection.ExecuteAsync(
                "delete from passkey where id = @id and user_id = @userId",
                new { id, userId },
                transaction) == 1;
            if (removed)
            {
                await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "passkey.removed");
            }

            return removed;
        }, cancellationToken);
}
