using System.Security.Claims;
using Dabu.Core.Audit;
using Dabu.Core.Users;

namespace Dabu.Api.Accounts;

public static class SessionEndpoints
{
    public static void MapSessionEndpoints(this IEndpointRouteBuilder app)
    {
        var sessions = app.MapGroup("/api/v1/sessions");

        sessions.MapGet("", ListSessions);
        sessions.MapDelete("/others", EndOtherSessions);
        sessions.MapDelete("/{id:regex(^[0-9a-f]{{64}}$)}", EndSession);
    }

    private static async Task<IEnumerable<SessionView>> ListSessions(
        ClaimsPrincipal principal,
        ISessionStore sessions,
        CancellationToken cancellationToken)
    {
        var current = SessionCookie.CurrentSessionId(principal);
        var list = await sessions.ListAsync(SessionCookie.RequiredUserId(principal), cancellationToken);
        return list.Select(session => SessionView.From(session, session.Id == current));
    }

    private static async Task<IResult> EndSession(
        string id,
        HttpContext context,
        ISessionStore sessions,
        IAuditLog audit,
        CancellationToken cancellationToken)
    {
        if (!await sessions.EndAsync(SessionCookie.RequiredUserId(context.User), id, cancellationToken))
        {
            return Results.NotFound();
        }

        await audit.RecordAsync(Actors.From(context), "session.ended", id, cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> EndOtherSessions(
        HttpContext context,
        ISessionStore sessions,
        IAuditLog audit,
        CancellationToken cancellationToken)
    {
        var ended = await sessions.EndAllExceptAsync(
            SessionCookie.RequiredUserId(context.User),
            SessionCookie.CurrentSessionId(context.User),
            cancellationToken);
        await audit.RecordAsync(Actors.From(context), "session.ended_others", ended.ToString(), cancellationToken);
        return Results.Ok(new { ended });
    }

    private sealed record SessionView(
        string Id,
        string? UserAgent,
        string? Address,
        DateTimeOffset CreatedAt,
        DateTimeOffset LastSeenAt,
        bool Current)
    {
        public static SessionView From(SessionSummary session, bool current) =>
            new(session.Id, session.UserAgent, session.Address, session.CreatedAt, session.LastSeenAt, current);
    }
}
