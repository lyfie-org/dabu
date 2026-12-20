using Dabu.Api.Accounts;
using Dabu.Core.Audit;
using Dabu.Core.Security;
using Dabu.Core.Users;
using Microsoft.AspNetCore.Authentication;

namespace Dabu.Api.Security;

public static class ExternalSignInEndpoints
{
    private static readonly TimeSpan LinkWindow = TimeSpan.FromMinutes(10);

    public static void MapExternalSignInEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/session/oidc", Start).AllowAnonymous();
        app.MapGet("/api/v1/session/oidc/complete", Complete).AllowAnonymous();

        var security = app.MapGroup("/api/v1/security/external");
        security.MapPost("/link", PrepareLink);
        security.MapPost("/unlink", Unlink);
    }

    private static IResult Start(ExternalSignIn externalSignIn) =>
        externalSignIn.Configured
            ? Results.Challenge(
                new AuthenticationProperties { RedirectUri = "/api/v1/session/oidc/complete" },
                [ExternalSignIn.OidcScheme])
            : Results.NotFound();

    private static async Task<IResult> Complete(
        HttpContext context,
        ExternalSignIn externalSignIn,
        IExternalLoginStore logins,
        IAuthChallengeStore challenges,
        IUserStore users,
        IAuditLog audit,
        TimeProvider time,
        ILogger<ExternalSignIn> logger,
        CancellationToken cancellationToken)
    {
        if (!externalSignIn.Configured)
        {
            return Results.NotFound();
        }

        var external = await context.AuthenticateAsync(ExternalSignIn.CookieScheme);
        await context.SignOutAsync(ExternalSignIn.CookieScheme);
        if (external.Principal?.FindFirst("sub") is not { } subjectClaim)
        {
            logger.LogWarning("Single sign-on finished without a subject claim, so nobody was signed in");
            return Results.Redirect("/?signin=failed");
        }

        var issuer = subjectClaim.Issuer;
        var subject = subjectClaim.Value;

        var linkToken = ChallengeCookie.ExternalLink.Read(context);
        if (linkToken is not null)
        {
            return await LinkAsync(context, linkToken, issuer, subject, logins, challenges, time, cancellationToken);
        }

        var userId = await logins.FindUserAsync(issuer, subject, cancellationToken);
        var user = userId is { } id ? await users.FindByIdAsync(id, cancellationToken) : null;
        if (user is null)
        {
            return Results.Redirect("/?signin=unlinked");
        }

        await SessionCookie.SignInAsync(context, user);
        await audit.RecordAsync(new Actor(user.Id, Actors.AddressOf(context)), "sign_in", "oidc", cancellationToken);
        return Results.Redirect("/");
    }

    private static async Task<IResult> LinkAsync(
        HttpContext context,
        string token,
        string issuer,
        string subject,
        IExternalLoginStore logins,
        IAuthChallengeStore challenges,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var challenge = await challenges.FindAsync(token, ChallengeKind.ExternalLink, cancellationToken);
        await challenges.RemoveAsync(token, cancellationToken);
        ChallengeCookie.ExternalLink.Clear(context);
        if (challenge?.UserId is not { } userId)
        {
            return Results.Redirect("/settings?link=expired");
        }

        var linked = await logins.TryLinkAsync(
            new ExternalLogin(issuer, subject, userId, time.GetUtcNow()),
            new Actor(userId, Actors.AddressOf(context)),
            cancellationToken);
        return Results.Redirect(linked ? "/settings?link=done" : "/settings?link=taken");
    }

    private static async Task<IResult> PrepareLink(
        PasswordRequest request,
        HttpContext context,
        ExternalSignIn externalSignIn,
        IUserStore users,
        IAuthChallengeStore challenges,
        PasswordConfirmation confirmation,
        CancellationToken cancellationToken)
    {
        if (!externalSignIn.Configured)
        {
            return Results.NotFound();
        }

        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        if (!confirmation.Matches(user, request.Password))
        {
            return PasswordConfirmation.Refused;
        }

        var token = await challenges.CreateAsync(ChallengeKind.ExternalLink, user.Id, null, LinkWindow, cancellationToken);
        ChallengeCookie.ExternalLink.Set(context, token);
        return Results.NoContent();
    }

    private static async Task<IResult> Unlink(
        PasswordRequest request,
        HttpContext context,
        IUserStore users,
        IExternalLoginStore logins,
        PasswordConfirmation confirmation,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        if (!confirmation.Matches(user, request.Password))
        {
            return PasswordConfirmation.Refused;
        }

        await logins.UnlinkAllAsync(user.Id, Actors.From(context), cancellationToken);
        return Results.NoContent();
    }
}
