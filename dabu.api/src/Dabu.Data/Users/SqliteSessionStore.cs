using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Dabu.Core.Users;
using Dapper;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;

namespace Dabu.Data.Users;

public sealed class SqliteSessionStore(SqliteDatabase database, SqliteWriter writer, TimeProvider time) : ITicketStore, ISessionStore
{
    private const int MaxUserAgentLength = 256;
    private static readonly TimeSpan DefaultLifetime = TimeSpan.FromDays(14);
    private static readonly TimeSpan LastSeenPrecision = TimeSpan.FromMinutes(5);

    public const string SessionIdClaimType = "dabu:session";

    public Task<string> StoreAsync(AuthenticationTicket ticket) => StoreAsync(ticket, CancellationToken.None);

    public Task<string> StoreAsync(AuthenticationTicket ticket, CancellationToken cancellationToken) =>
        Store(ticket, null, null, cancellationToken);

    public Task<string> StoreAsync(AuthenticationTicket ticket, HttpContext httpContext, CancellationToken cancellationToken) =>
        Store(ticket, UserAgentOf(httpContext), ClientAddress.Of(httpContext), cancellationToken);

    public Task RenewAsync(string key, AuthenticationTicket ticket) => RenewAsync(key, ticket, CancellationToken.None);

    public Task RenewAsync(string key, AuthenticationTicket ticket, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            (connection, transaction) => connection.ExecuteAsync(
                "update session set ticket = @Ticket, expires_at = @ExpiresAt, last_seen_at = @Now where id = @Id",
                new { Id = Hash(key), Ticket = Serialize(ticket), ExpiresAt = ExpiresAt(ticket), Now = time.GetUtcNow() },
                transaction),
            cancellationToken);

    public Task<AuthenticationTicket?> RetrieveAsync(string key) => RetrieveAsync(key, CancellationToken.None);

    public async Task<AuthenticationTicket?> RetrieveAsync(string key, CancellationToken cancellationToken)
    {
        var id = Hash(key);
        var now = time.GetUtcNow();
        await using var connection = await database.OpenAsync(cancellationToken);
        var session = await connection.QuerySingleOrDefaultAsync<StoredTicket>(new CommandDefinition(
            """
            select session.ticket, session.last_seen_at
            from session
            join app_user on app_user.id = session.user_id
            where session.id = @id and session.expires_at > @now and app_user.disabled_at is null
            """,
            new { id, now },
            cancellationToken: cancellationToken));

        if (session is null)
        {
            return null;
        }

        if (now - session.LastSeenAt > LastSeenPrecision)
        {
            await writer.WriteAsync(
                (writeConnection, transaction) => writeConnection.ExecuteAsync(
                    "update session set last_seen_at = @now where id = @id",
                    new { id, now },
                    transaction),
                cancellationToken);
        }

        var ticket = TicketSerializer.Default.Deserialize(session.Ticket);
        var identity = (ClaimsIdentity?)ticket?.Principal.Identity;
        identity?.AddClaim(new Claim(SessionIdClaimType, Convert.ToHexStringLower(id)));
        return ticket;
    }

    public Task RemoveAsync(string key) => RemoveAsync(key, CancellationToken.None);

    public Task RemoveAsync(string key, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            (connection, transaction) => connection.ExecuteAsync("delete from session where id = @Id", new { Id = Hash(key) }, transaction),
            cancellationToken);

    public async Task<IReadOnlyList<SessionSummary>> ListAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var sessions = await connection.QueryAsync<StoredSession>(new CommandDefinition(
            """
            select id, user_agent, address, created_at, last_seen_at
            from session
            where user_id = @userId and expires_at > @now
            order by last_seen_at desc
            """,
            new { userId, now = time.GetUtcNow() },
            cancellationToken: cancellationToken));
        return sessions
            .Select(session => new SessionSummary(
                Convert.ToHexStringLower(session.Id),
                session.UserAgent,
                session.Address,
                session.CreatedAt,
                session.LastSeenAt))
            .ToList();
    }

    public Task<bool> EndAsync(Guid userId, string sessionId, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            async (connection, transaction) => await connection.ExecuteAsync(
                "delete from session where id = @Id and user_id = @userId",
                new { Id = Convert.FromHexString(sessionId), userId },
                transaction) == 1,
            cancellationToken);

    public Task<int> EndAllExceptAsync(Guid userId, string keepSessionId, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            (connection, transaction) => connection.ExecuteAsync(
                "delete from session where user_id = @userId and id <> @Keep",
                new { userId, Keep = Convert.FromHexString(keepSessionId) },
                transaction),
            cancellationToken);

    private async Task<string> Store(AuthenticationTicket ticket, string? userAgent, string? address, CancellationToken cancellationToken)
    {
        var key = Base64Url(RandomNumberGenerator.GetBytes(32));
        var now = time.GetUtcNow();
        await writer.WriteAsync(
            (connection, transaction) => connection.ExecuteAsync(
                """
                insert into session (id, user_id, ticket, user_agent, address, created_at, last_seen_at, expires_at)
                values (@Id, @UserId, @Ticket, @UserAgent, @Address, @Now, @Now, @ExpiresAt)
                """,
                new
                {
                    Id = Hash(key),
                    UserId = Guid.Parse(ticket.Principal.FindFirstValue(ClaimTypes.NameIdentifier)!),
                    Ticket = Serialize(ticket),
                    UserAgent = userAgent,
                    Address = address,
                    Now = now,
                    ExpiresAt = ExpiresAt(ticket),
                },
                transaction),
            cancellationToken);
        return key;
    }

    private DateTimeOffset ExpiresAt(AuthenticationTicket ticket) => ticket.Properties.ExpiresUtc ?? time.GetUtcNow() + DefaultLifetime;

    private static byte[] Serialize(AuthenticationTicket ticket) => TicketSerializer.Default.Serialize(ticket);

    private static byte[] Hash(string key) => SHA256.HashData(Encoding.UTF8.GetBytes(key));

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string? UserAgentOf(HttpContext httpContext)
    {
        var userAgent = httpContext.Request.Headers.UserAgent.ToString();
        return userAgent.Length == 0 ? null : userAgent[..Math.Min(userAgent.Length, MaxUserAgentLength)];
    }

    private sealed record StoredTicket(byte[] Ticket, DateTimeOffset LastSeenAt);

    private sealed record StoredSession(byte[] Id, string? UserAgent, string? Address, DateTimeOffset CreatedAt, DateTimeOffset LastSeenAt);
}
