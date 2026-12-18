using Dabu.Core.Users;
using Dapper;

namespace Dabu.Data.Users;

internal sealed class SqliteUserStore(SqliteDatabase database) : IUserStore
{
    private const string SelectUser = "select id, user_name, display_name, password_hash, created_at from app_user";

    public async Task<bool> AnyAsync(CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(
            new CommandDefinition("select exists (select 1 from app_user)", cancellationToken: cancellationToken));
    }

    public async Task<bool> TryCreateFirstAsync(User user, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var inserted = await connection.ExecuteAsync(new CommandDefinition(
            """
            insert into app_user (id, user_name, display_name, password_hash, created_at)
            select @Id, @UserName, @DisplayName, @PasswordHash, @CreatedAt
            where not exists (select 1 from app_user)
            """,
            user,
            transaction,
            cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        return inserted == 1;
    }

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
}
