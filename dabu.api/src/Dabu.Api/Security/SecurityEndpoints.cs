using Dabu.Api.Accounts;
using Dabu.Core.Security;
using Dabu.Core.Users;

namespace Dabu.Api.Security;

public static class SecurityEndpoints
{
    public static void MapSecurityEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/security", GetOverview);
        app.MapGet("/api/v1/session/methods", GetSignInMethods).AllowAnonymous();
    }

    private static async Task<SecurityOverview> GetOverview(
        HttpContext context,
        IUserStore users,
        ITwoFactorStore twoFactor,
        IPasskeyStore passkeys,
        IExternalLoginStore logins,
        ExternalSignIn externalSignIn,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var totp = await twoFactor.GetTotpAsync(user.Id, cancellationToken);
        var keys = await passkeys.ListAsync(user.Id, cancellationToken);
        var linked = await logins.ListAsync(user.Id, cancellationToken);

        return new SecurityOverview(
            totp?.ConfirmedAt is not null,
            await twoFactor.CountRecoveryCodesAsync(user.Id, cancellationToken),
            RelyingParty.IsAvailable(context.Request),
            keys.Select(PasskeyEndpoints.ToView).ToList(),
            externalSignIn.Name is { } name ? new ExternalLoginView(name, linked.Count > 0) : null);
    }

    private static SignInMethods GetSignInMethods(HttpContext context, ExternalSignIn externalSignIn) =>
        new(RelyingParty.IsAvailable(context.Request), externalSignIn.Name);
}
