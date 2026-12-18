using System.Security.Claims;
using Dabu.Core.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace Dabu.Api.Accounts;

public static class AccountEndpoints
{
    public static void MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1");

        api.MapGet("/setup", GetSetupStatus).AllowAnonymous();
        api.MapPost("/setup", CreateFirstAccount).AllowAnonymous();
        api.MapPost("/session", SignIn).AllowAnonymous();
        api.MapDelete("/session", async (HttpContext context) =>
        {
            await context.SignOutAsync();
            return Results.NoContent();
        });
        api.MapGet("/me", GetCurrentUser);
    }

    private static async Task<SetupStatus> GetSetupStatus(IUserStore users, CancellationToken cancellationToken) =>
        new(!await users.AnyAsync(cancellationToken));

    private static async Task<IResult> CreateFirstAccount(
        CreateFirstAccountRequest request,
        IUserStore users,
        IPasswordHasher<User> hasher,
        TimeProvider time,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var user = new User(Guid.CreateVersion7(now), request.UserName, request.DisplayName.Trim(), "", now);
        user = user with { PasswordHash = hasher.HashPassword(user, request.Password) };

        if (!await users.TryCreateFirstAsync(user, cancellationToken))
        {
            return Results.Problem("This server already has an account. Sign in instead.", statusCode: StatusCodes.Status409Conflict);
        }

        await SessionCookie.SignInAsync(context, user);
        return Results.Created("/api/v1/me", ToCurrentUser(user));
    }

    private static async Task<IResult> SignIn(
        SignInRequest request,
        IUserStore users,
        IPasswordHasher<User> hasher,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var user = await users.FindByUserNameAsync(request.UserName, cancellationToken);
        var verified = user is null
            ? UnknownUser.Verify(hasher, request.Password)
            : hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) != PasswordVerificationResult.Failed;

        if (user is null || !verified)
        {
            return Results.Problem("That username and password do not match.", statusCode: StatusCodes.Status401Unauthorized);
        }

        await SessionCookie.SignInAsync(context, user);
        return Results.Ok(ToCurrentUser(user));
    }

    private static async Task<IResult> GetCurrentUser(ClaimsPrincipal principal, IUserStore users, CancellationToken cancellationToken)
    {
        var user = SessionCookie.UserId(principal) is { } id ? await users.FindByIdAsync(id, cancellationToken) : null;
        return user is null ? Results.Unauthorized() : Results.Ok(ToCurrentUser(user));
    }

    private static CurrentUser ToCurrentUser(User user) => new(user.Id, user.UserName, user.DisplayName);

    private static class UnknownUser
    {
        private static readonly User Placeholder = new(Guid.Empty, "", "", "", DateTimeOffset.UnixEpoch);
        private static string? placeholderHash;

        public static bool Verify(IPasswordHasher<User> hasher, string password)
        {
            placeholderHash ??= hasher.HashPassword(Placeholder, Guid.NewGuid().ToString());
            hasher.VerifyHashedPassword(Placeholder, placeholderHash, password);
            return false;
        }
    }
}
