using Dabu.Core.Audit;
using Dabu.Core.Users;
using Dabu.Data.Audit;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Dabu.Data.Users;

internal sealed class SqliteUserStore(SqliteDatabase database, SqliteWriter writer, TimeProvider time) : IUserStore
{
    private const string SelectUser =
        "select id, household_id, user_name, display_name, password_hash, role, created_at, disabled_at from app_user";

    public async Task<bool> AnyAsync(CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(
            new CommandDefinition("select exists (select 1 from app_user)", cancellationToken: cancellationToken));
    }

    public Task<bool> TryCreateFirstAsync(User user, string householdName, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            if (await connection.ExecuteScalarAsync<bool>("select exists (select 1 from app_user)", transaction: transaction))
            {
                return false;
            }

            await connection.ExecuteAsync(
                "insert into household (id, name, created_at) values (@HouseholdId, @Name, @CreatedAt)",
                new { user.HouseholdId, Name = householdName, user.CreatedAt },
                transaction);
            await InsertAsync(connection, transaction, user);
            await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "user.created", user.UserName);
            return true;
        }, cancellationToken);

    public Task<bool> TryCreateMemberAsync(User user, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var taken = await connection.ExecuteScalarAsync<bool>(
                "select exists (select 1 from app_user where user_name = @UserName)",
                new { user.UserName },
                transaction);
            if (taken)
            {
                return false;
            }

            await InsertAsync(connection, transaction, user);
            await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "user.created", user.UserName);
            return true;
        }, cancellationToken);

    public async Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<User>(
            new CommandDefinition($"{SelectUser} where id = @id", new { id }, cancellationToken: cancellationToken));
    }

    public async Task<User?> FindByUserNameAsync(string userName, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<User>(
            new CommandDefinition($"{SelectUser} where user_name = @userName", new { userName }, cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<User>> ListHouseholdAsync(Guid householdId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var users = await connection.QueryAsync<User>(new CommandDefinition(
            $"{SelectUser} where household_id = @householdId order by created_at",
            new { householdId },
            cancellationToken: cancellationToken));
        return users.AsList();
    }

    public Task SetDisabledAsync(Guid id, bool disabled, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var now = time.GetUtcNow();
            await connection.ExecuteAsync(
                "update app_user set disabled_at = @DisabledAt where id = @id",
                new { id, DisabledAt = disabled ? now : (DateTimeOffset?)null },
                transaction);
            if (disabled)
            {
                await connection.ExecuteAsync("delete from session where user_id = @id", new { id }, transaction);
            }

            await AuditTrail.AppendAsync(connection, transaction, now, actor, disabled ? "user.disabled" : "user.enabled", id.ToString());
        }, cancellationToken);

    private static Task InsertAsync(SqliteConnection connection, SqliteTransaction transaction, User user) =>
        connection.ExecuteAsync(
            """
            insert into app_user (id, household_id, user_name, display_name, password_hash, role, created_at)
            values (@Id, @HouseholdId, @UserName, @DisplayName, @PasswordHash, @Role, @CreatedAt)
            """,
            new
            {
                user.Id,
                user.HouseholdId,
                user.UserName,
                user.DisplayName,
                user.PasswordHash,
                Role = user.Role.ToString().ToLowerInvariant(),
                user.CreatedAt,
            },
            transaction);
}
