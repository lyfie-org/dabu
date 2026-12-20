using Dabu.Api.Accounts;
using Dabu.Core.Audit;
using Dabu.Core.Security;
using Dabu.Core.Users;

namespace Dabu.Api.Security;

public static class TwoFactorEndpoints
{
    public const int MaxCodeAttempts = 5;
    public static readonly TimeSpan SignInWindow = TimeSpan.FromMinutes(5);

    private const string Issuer = "Dabu";

    public static void MapTwoFactorEndpoints(this IEndpointRouteBuilder app)
    {
        var security = app.MapGroup("/api/v1/security");
        security.MapPost("/totp", StartTotp);
        security.MapPost("/totp/confirm", ConfirmTotp);
        security.MapPost("/totp/disable", DisableTotp);
        security.MapPost("/recovery-codes", ReplaceRecoveryCodes);

        app.MapPost("/api/v1/session/second-factor", CompleteSignIn).AllowAnonymous();
    }

    private static async Task<IResult> StartTotp(
        PasswordRequest request,
        HttpContext context,
        IUserStore users,
        ITwoFactorStore twoFactor,
        PasswordConfirmation confirmation,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        if (!confirmation.Matches(user, request.Password))
        {
            return PasswordConfirmation.Refused;
        }

        if (await twoFactor.GetTotpAsync(user.Id, cancellationToken) is { ConfirmedAt: not null })
        {
            return Results.Problem("Two-step sign-in is already on.", statusCode: StatusCodes.Status409Conflict);
        }

        var secret = Totp.NewSecret();
        await twoFactor.BeginTotpAsync(user.Id, secret, Actors.From(context), cancellationToken);
        return Results.Ok(new TotpSetup(Totp.ToBase32(secret), Totp.SetupUri(secret, Issuer, user.UserName)));
    }

    private static async Task<IResult> ConfirmTotp(
        CodeRequest request,
        HttpContext context,
        IUserStore users,
        ITwoFactorStore twoFactor,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var state = await twoFactor.GetTotpAsync(user.Id, cancellationToken);
        if (state is null || state.ConfirmedAt is not null)
        {
            return Results.Problem("Start two-step setup first.", statusCode: StatusCodes.Status409Conflict);
        }

        if (Totp.MatchingStep(state.Secret, request.Code, time.GetUtcNow()) is not { } step)
        {
            return Results.Problem(
                "That code is not right. Check that the time on your phone is correct and try again.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var codes = RecoveryCodes.Generate();
        await twoFactor.ConfirmTotpAsync(user.Id, step, codes.Select(RecoveryCodes.Hash).ToList(), Actors.From(context), cancellationToken);
        return Results.Ok(new RecoveryCodeList(codes));
    }

    private static async Task<IResult> DisableTotp(
        PasswordRequest request,
        HttpContext context,
        IUserStore users,
        ITwoFactorStore twoFactor,
        PasswordConfirmation confirmation,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        if (!confirmation.Matches(user, request.Password))
        {
            return PasswordConfirmation.Refused;
        }

        await twoFactor.DisableTotpAsync(user.Id, Actors.From(context), cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> ReplaceRecoveryCodes(
        PasswordRequest request,
        HttpContext context,
        IUserStore users,
        ITwoFactorStore twoFactor,
        PasswordConfirmation confirmation,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        if (!confirmation.Matches(user, request.Password))
        {
            return PasswordConfirmation.Refused;
        }

        if (await twoFactor.GetTotpAsync(user.Id, cancellationToken) is not { ConfirmedAt: not null })
        {
            return Results.Problem("Turn on two-step sign-in first.", statusCode: StatusCodes.Status409Conflict);
        }

        var codes = RecoveryCodes.Generate();
        await twoFactor.ReplaceRecoveryCodesAsync(user.Id, codes.Select(RecoveryCodes.Hash).ToList(), Actors.From(context), cancellationToken);
        return Results.Ok(new RecoveryCodeList(codes));
    }

    private static async Task<IResult> CompleteSignIn(
        CodeRequest request,
        HttpContext context,
        IAuthChallengeStore challenges,
        IUserStore users,
        ITwoFactorStore twoFactor,
        ISignInThrottle throttle,
        IAuditLog audit,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var token = ChallengeCookie.SignIn.Read(context);
        var challenge = token is null ? null : await challenges.FindAsync(token, ChallengeKind.SecondFactor, cancellationToken);
        var user = challenge?.UserId is { } userId ? await users.FindByIdAsync(userId, cancellationToken) : null;
        if (token is null || user is null || user.DisabledAt is not null)
        {
            return Results.Problem("Your sign-in has expired. Enter your password again.", statusCode: StatusCodes.Status401Unauthorized);
        }

        var actor = new Actor(user.Id, Actors.AddressOf(context));
        var method = await VerifyAsync(user, request.Code, twoFactor, time, cancellationToken);
        if (method is null)
        {
            var attempts = await challenges.RecordAttemptAsync(token, cancellationToken);
            await throttle.RecordFailureAsync(user.UserName, actor.Address, cancellationToken);
            await audit.RecordAsync(actor, "sign_in.failed", "second_factor", cancellationToken);
            if (attempts < MaxCodeAttempts)
            {
                return Results.Problem("That code is not right.", statusCode: StatusCodes.Status401Unauthorized);
            }

            await challenges.RemoveAsync(token, cancellationToken);
            ChallengeCookie.SignIn.Clear(context);
            return Results.Problem("Too many wrong codes. Enter your password again.", statusCode: StatusCodes.Status401Unauthorized);
        }

        await challenges.RemoveAsync(token, cancellationToken);
        ChallengeCookie.SignIn.Clear(context);
        await throttle.ClearAsync(user.UserName, cancellationToken);
        await SessionCookie.SignInAsync(context, user);
        await audit.RecordAsync(actor, "sign_in", method, cancellationToken);
        return Results.Ok(CurrentUser.From(user));
    }

    private static async Task<string?> VerifyAsync(
        User user,
        string code,
        ITwoFactorStore twoFactor,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var state = await twoFactor.GetTotpAsync(user.Id, cancellationToken);
        if (state is { ConfirmedAt: not null }
            && Totp.MatchingStep(state.Secret, code, time.GetUtcNow()) is { } step
            && await twoFactor.TryUseTotpStepAsync(user.Id, step, cancellationToken))
        {
            return "totp";
        }

        return await twoFactor.TryUseRecoveryCodeAsync(user.Id, RecoveryCodes.Hash(code), cancellationToken)
            ? "recovery_code"
            : null;
    }
}
