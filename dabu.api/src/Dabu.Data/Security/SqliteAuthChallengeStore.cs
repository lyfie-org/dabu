using Dabu.Core.Security;
using Dapper;

namespace Dabu.Data.Security;

internal sealed class SqliteAuthChallengeStore(SqliteDatabase database, SqliteWriter writer, TimeProvider time) : IAuthChallengeStore
{
    public async Task<string> CreateAsync(
        ChallengeKind kind,
        Guid? userId,
        string? state,
        TimeSpan lifetime,
        CancellationToken cancellationToken)
    {
        var token = SecretTokens.New();
        await writer.WriteAsync(
            (connection, transaction) => connection.ExecuteAsync(
                """
                insert into auth_challenge (id, kind, user_id, state, expires_at)
                values (@Id, @Kind, @userId, @state, @ExpiresAt)
                """,
                new { Id = SecretTokens.Hash(token), Kind = Column(kind), userId, state, ExpiresAt = time.GetUtcNow() + lifetime },
                transaction),
            cancellationToken);
        return token;
    }

    public async Task<AuthChallenge?> FindAsync(string token, ChallengeKind kind, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<AuthChallenge>(new CommandDefinition(
            "select user_id, state, attempts from auth_challenge where id = @Id and kind = @Kind and expires_at > @Now",
            new { Id = SecretTokens.Hash(token), Kind = Column(kind), Now = time.GetUtcNow() },
            cancellationToken: cancellationToken));
    }

    public async Task<AuthChallenge?> FindLatestForUserAsync(Guid userId, ChallengeKind kind, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        return await connection.QueryFirstOrDefaultAsync<AuthChallenge>(new CommandDefinition(
            """
            select user_id, state, attempts from auth_challenge
            where user_id = @userId and kind = @Kind and expires_at > @Now
            order by expires_at desc
            """,
            new { userId, Kind = Column(kind), Now = time.GetUtcNow() },
            cancellationToken: cancellationToken));
    }

    public Task<int> RecordAttemptAsync(string token, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            (connection, transaction) => connection.ExecuteScalarAsync<int>(
                "update auth_challenge set attempts = attempts + 1 where id = @Id returning attempts",
                new { Id = SecretTokens.Hash(token) },
                transaction),
            cancellationToken);

    public Task RemoveAsync(string token, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            (connection, transaction) => connection.ExecuteAsync(
                "delete from auth_challenge where id = @Id",
                new { Id = SecretTokens.Hash(token) },
                transaction),
            cancellationToken);

    public Task RemoveForUserAsync(Guid userId, ChallengeKind kind, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            (connection, transaction) => connection.ExecuteAsync(
                "delete from auth_challenge where user_id = @userId and kind = @Kind",
                new { userId, Kind = Column(kind) },
                transaction),
            cancellationToken);

    private static string Column(ChallengeKind kind) => kind switch
    {
        ChallengeKind.SecondFactor => "second_factor",
        ChallengeKind.PasskeyRegistration => "passkey_registration",
        ChallengeKind.PasskeySignIn => "passkey_sign_in",
        ChallengeKind.ExternalLink => "external_link",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}
