using Dabu.Core.Audit;
using Dabu.Core.Security;
using Dabu.Data.Audit;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Dabu.Data.Security;

internal sealed class SqliteTwoFactorStore(SqliteDatabase database, SqliteWriter writer, TimeProvider time) : ITwoFactorStore
{
    public async Task<TotpState?> GetTotpAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<TotpState>(new CommandDefinition(
            "select secret, confirmed_at, last_used_step from totp_secret where user_id = @userId",
            new { userId },
            cancellationToken: cancellationToken));
    }

    public Task BeginTotpAsync(Guid userId, byte[] secret, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            await connection.ExecuteAsync(
                """
                insert into totp_secret (user_id, secret) values (@userId, @secret)
                on conflict (user_id) do update set secret = excluded.secret, confirmed_at = null, last_used_step = 0
                where totp_secret.confirmed_at is null
                """,
                new { userId, secret },
                transaction);
            await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "totp.setup_started");
        }, cancellationToken);

    public Task ConfirmTotpAsync(
        Guid userId,
        long step,
        IReadOnlyList<byte[]> recoveryCodeHashes,
        Actor actor,
        CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var now = time.GetUtcNow();
            await connection.ExecuteAsync(
                "update totp_secret set confirmed_at = @now, last_used_step = @step where user_id = @userId",
                new { userId, step, now },
                transaction);
            await ReplaceCodesAsync(connection, transaction, userId, recoveryCodeHashes, now);
            await AuditTrail.AppendAsync(connection, transaction, now, actor, "totp.enabled");
        }, cancellationToken);

    public Task<bool> TryUseTotpStepAsync(Guid userId, long step, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            async (connection, transaction) => await connection.ExecuteAsync(
                """
                update totp_secret set last_used_step = @step
                where user_id = @userId and confirmed_at is not null and last_used_step < @step
                """,
                new { userId, step },
                transaction) == 1,
            cancellationToken);

    public Task DisableTotpAsync(Guid userId, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            await connection.ExecuteAsync(
                """
                delete from totp_secret where user_id = @userId;
                delete from recovery_code where user_id = @userId;
                """,
                new { userId },
                transaction);
            await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "totp.disabled");
        }, cancellationToken);

    public async Task<int> CountRecoveryCodesAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "select count(*) from recovery_code where user_id = @userId and used_at is null",
            new { userId },
            cancellationToken: cancellationToken));
    }

    public Task ReplaceRecoveryCodesAsync(Guid userId, IReadOnlyList<byte[]> hashes, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var now = time.GetUtcNow();
            await ReplaceCodesAsync(connection, transaction, userId, hashes, now);
            await AuditTrail.AppendAsync(connection, transaction, now, actor, "recovery_codes.replaced");
        }, cancellationToken);

    public Task<bool> TryUseRecoveryCodeAsync(Guid userId, byte[] hash, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            async (connection, transaction) => await connection.ExecuteAsync(
                """
                update recovery_code set used_at = @now
                where id = (
                    select id from recovery_code
                    where user_id = @userId and code_hash = @hash and used_at is null
                    limit 1)
                """,
                new { userId, hash, now = time.GetUtcNow() },
                transaction) == 1,
            cancellationToken);

    private static async Task ReplaceCodesAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Guid userId,
        IReadOnlyList<byte[]> hashes,
        DateTimeOffset now)
    {
        await connection.ExecuteAsync("delete from recovery_code where user_id = @userId", new { userId }, transaction);
        await connection.ExecuteAsync(
            "insert into recovery_code (id, user_id, code_hash) values (@Id, @UserId, @CodeHash)",
            hashes.Select(hash => new { Id = Guid.CreateVersion7(now), UserId = userId, CodeHash = hash }),
            transaction);
    }
}
