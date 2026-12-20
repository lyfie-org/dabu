using System.Security.Claims;
using Dabu.Api.Security;
using Dabu.Core.Audit;
using Dabu.Core.Security;
using Dabu.Core.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace Dabu.Api.Accounts;

public static class AccountEndpoints
{
    private const string HouseholdName = "Home";

    public static void MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1");

        api.MapGet("/setup", GetSetupStatus).AllowAnonymous();
        api.MapPost("/setup", CreateFirstAccount).AllowAnonymous();
        api.MapPost("/session", SignIn).AllowAnonymous();
        api.MapDelete("/session", SignOut);
        api.MapGet("/me", GetCurrentUser);
    }

    private static async Task<SetupStatus> GetSetupStatus(IUserStore users, CancellationToken cancellationToken) =>
        new(!await users.AnyAsync(cancellationToken));

    private static async Task<IResult> CreateFirstAccount(
        NewUserRequest request,
        IUserStore users,
        IPasswordHasher<User> hasher,
        TimeProvider time,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var user = new User(Guid.CreateVersion7(now), Guid.CreateVersion7(now), request.UserName, request.DisplayName.Trim(), "", UserRole.Admin, now, null);
        user = user with { PasswordHash = hasher.HashPassword(user, request.Password) };

        var actor = new Actor(user.Id, Actors.AddressOf(context));
        if (!await users.TryCreateFirstAsync(user, HouseholdName, actor, cancellationToken))
        {
            return Results.Problem("This server already has an account. Sign in instead.", statusCode: StatusCodes.Status409Conflict);
        }

        await SessionCookie.SignInAsync(context, user);
        return Results.Created("/api/v1/me", CurrentUser.From(user));
    }

    private static async Task<IResult> SignIn(
        SignInRequest request,
        IUserStore users,
        ISignInThrottle throttle,
        ITwoFactorStore twoFactor,
        IAuthChallengeStore challenges,
        IAuditLog audit,
        IPasswordHasher<User> hasher,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var address = Actors.AddressOf(context);
        if (await throttle.RetryAfterAsync(request.UserName, address, cancellationToken) is { } wait)
        {
            context.Response.Headers.RetryAfter = ((int)Math.Ceiling(wait.TotalSeconds)).ToString();
            var minutes = (int)Math.Ceiling(wait.TotalMinutes);
            return Results.Problem(
                $"Too many failed sign-ins. Try again in {minutes} {(minutes == 1 ? "minute" : "minutes")}.",
                statusCode: StatusCodes.Status429TooManyRequests);
        }

        var user = await users.FindByUserNameAsync(request.UserName, cancellationToken);
        var passwordMatches = PasswordMatches(hasher, user, request.Password);
        if (user is null || user.DisabledAt is not null || !passwordMatches)
        {
            await throttle.RecordFailureAsync(request.UserName, address, cancellationToken);
            await audit.RecordAsync(new Actor(user?.Id, address), "sign_in.failed", null, cancellationToken);
            return Results.Problem("That username and password do not match.", statusCode: StatusCodes.Status401Unauthorized);
        }

        if (await twoFactor.GetTotpAsync(user.Id, cancellationToken) is { ConfirmedAt: not null })
        {
            var token = await challenges.CreateAsync(ChallengeKind.SecondFactor, user.Id, null, TwoFactorEndpoints.SignInWindow, cancellationToken);
            ChallengeCookie.SignIn.Set(context, token);
            return Results.Accepted(value: new SecondFactorRequired("totp"));
        }

        await throttle.ClearAsync(request.UserName, cancellationToken);
        await SessionCookie.SignInAsync(context, user);
        await audit.RecordAsync(new Actor(user.Id, address), "sign_in", "password", cancellationToken);
        return Results.Ok(CurrentUser.From(user));
    }

    private static async Task<IResult> SignOut(HttpContext context, IAuditLog audit, CancellationToken cancellationToken)
    {
        var actor = Actors.From(context);
        await context.SignOutAsync();
        await audit.RecordAsync(actor, "sign_out", null, cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> GetCurrentUser(ClaimsPrincipal principal, IUserStore users, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(SessionCookie.RequiredUserId(principal), cancellationToken);
        return user is null ? Results.Unauthorized() : Results.Ok(CurrentUser.From(user));
    }

    private static bool PasswordMatches(IPasswordHasher<User> hasher, User? user, string password)
    {
        return user is null
            ? UnknownUser.Verify(hasher, password)
            : hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;
    }

    private static class UnknownUser
    {
        private static readonly User Placeholder = new(Guid.Empty, Guid.Empty, "", "", "", UserRole.Member, DateTimeOffset.UnixEpoch, null);
        private static string? placeholderHash;

        public static bool Verify(IPasswordHasher<User> hasher, string password)
        {
            placeholderHash ??= hasher.HashPassword(Placeholder, Guid.NewGuid().ToString());
            hasher.VerifyHashedPassword(Placeholder, placeholderHash, password);
            return false;
        }
    }
}
