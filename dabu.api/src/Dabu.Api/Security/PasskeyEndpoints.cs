using System.Buffers.Text;
using Dabu.Api.Accounts;
using Dabu.Core.Audit;
using Dabu.Core.Security;
using Dabu.Core.Users;
using Fido2NetLib;
using Fido2NetLib.Objects;

namespace Dabu.Api.Security;

public static class PasskeyEndpoints
{
    private static readonly TimeSpan CeremonyWindow = TimeSpan.FromMinutes(5);

    public static void MapPasskeyEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/security/passkeys/options", RegistrationOptions);
        app.MapPost("/api/v1/security/passkeys", Register);
        app.MapPost("/api/v1/security/passkeys/{id}/remove", Remove);

        app.MapPost("/api/v1/session/passkey/options", SignInOptions).AllowAnonymous();
        app.MapPost("/api/v1/session/passkey", SignIn).AllowAnonymous();
    }

    private static async Task<IResult> RegistrationOptions(
        PasswordRequest request,
        HttpContext context,
        IUserStore users,
        IPasskeyStore passkeys,
        IAuthChallengeStore challenges,
        PasswordConfirmation confirmation,
        CancellationToken cancellationToken)
    {
        if (!RelyingParty.IsAvailable(context.Request))
        {
            return RelyingParty.Unavailable;
        }

        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        if (!confirmation.Matches(user, request.Password))
        {
            return PasswordConfirmation.Refused;
        }

        var existing = await passkeys.ListAsync(user.Id, cancellationToken);
        var options = RelyingParty.For(context.Request).RequestNewCredential(new RequestNewCredentialParams
        {
            User = new Fido2User { Id = user.Id.ToByteArray(bigEndian: true), Name = user.UserName, DisplayName = user.DisplayName },
            ExcludeCredentials = existing.Select(passkey => new PublicKeyCredentialDescriptor(passkey.Id)).ToList(),
            AuthenticatorSelection = new AuthenticatorSelection
            {
                ResidentKey = ResidentKeyRequirement.Required,
                UserVerification = UserVerificationRequirement.Required,
            },
            AttestationPreference = AttestationConveyancePreference.None,
        });

        var token = await challenges.CreateAsync(ChallengeKind.PasskeyRegistration, user.Id, options.ToJson(), CeremonyWindow, cancellationToken);
        ChallengeCookie.Security.Set(context, token);
        return Results.Content(options.ToJson(), "application/json");
    }

    private static async Task<IResult> Register(
        NewPasskeyRequest request,
        HttpContext context,
        IUserStore users,
        IPasskeyStore passkeys,
        IAuthChallengeStore challenges,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var token = ChallengeCookie.Security.Read(context);
        var challenge = token is null ? null : await challenges.FindAsync(token, ChallengeKind.PasskeyRegistration, cancellationToken);
        if (token is null || challenge?.UserId != user.Id || challenge.State is null)
        {
            return Results.Problem("Adding the passkey took too long. Try again.", statusCode: StatusCodes.Status400BadRequest);
        }

        await challenges.RemoveAsync(token, cancellationToken);
        ChallengeCookie.Security.Clear(context);

        RegisteredPublicKeyCredential credential;
        try
        {
            credential = await RelyingParty.For(context.Request).MakeNewCredentialAsync(new MakeNewCredentialParams
            {
                AttestationResponse = request.Credential,
                OriginalOptions = CredentialCreateOptions.FromJson(challenge.State),
                IsCredentialIdUniqueToUserCallback = async (args, callbackCancellation) =>
                    !await passkeys.ExistsAsync(args.CredentialId, callbackCancellation),
            }, cancellationToken);
        }
        catch (Fido2VerificationException)
        {
            return Results.Problem("The passkey could not be verified. Try again.", statusCode: StatusCodes.Status400BadRequest);
        }

        var passkey = new Passkey(credential.Id, user.Id, credential.PublicKey, credential.SignCount, request.Name.Trim(), time.GetUtcNow(), null);
        await passkeys.AddAsync(passkey, Actors.From(context), cancellationToken);
        return Results.Created($"/api/v1/security/passkeys/{Base64Url.EncodeToString(passkey.Id)}", ToView(passkey));
    }

    private static async Task<IResult> Remove(
        string id,
        PasswordRequest request,
        HttpContext context,
        IUserStore users,
        IPasskeyStore passkeys,
        PasswordConfirmation confirmation,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        if (!confirmation.Matches(user, request.Password))
        {
            return PasswordConfirmation.Refused;
        }

        if (!Base64Url.IsValid(id) || !await passkeys.RemoveAsync(user.Id, Base64Url.DecodeFromChars(id), Actors.From(context), cancellationToken))
        {
            return Results.NotFound();
        }

        return Results.NoContent();
    }

    private static async Task<IResult> SignInOptions(HttpContext context, IAuthChallengeStore challenges, CancellationToken cancellationToken)
    {
        if (!RelyingParty.IsAvailable(context.Request))
        {
            return RelyingParty.Unavailable;
        }

        var options = RelyingParty.For(context.Request).GetAssertionOptions(new GetAssertionOptionsParams
        {
            AllowedCredentials = [],
            UserVerification = UserVerificationRequirement.Required,
        });
        var token = await challenges.CreateAsync(ChallengeKind.PasskeySignIn, null, options.ToJson(), CeremonyWindow, cancellationToken);
        ChallengeCookie.SignIn.Set(context, token);
        return Results.Content(options.ToJson(), "application/json");
    }

    private static async Task<IResult> SignIn(
        AuthenticatorAssertionRawResponse assertion,
        HttpContext context,
        IAuthChallengeStore challenges,
        IPasskeyStore passkeys,
        IUserStore users,
        IAuditLog audit,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var rejected = Results.Problem("That passkey cannot sign in here.", statusCode: StatusCodes.Status401Unauthorized);
        var token = ChallengeCookie.SignIn.Read(context);
        var challenge = token is null ? null : await challenges.FindAsync(token, ChallengeKind.PasskeySignIn, cancellationToken);
        if (token is null || challenge?.State is null)
        {
            return Results.Problem("Signing in took too long. Try again.", statusCode: StatusCodes.Status401Unauthorized);
        }

        await challenges.RemoveAsync(token, cancellationToken);
        ChallengeCookie.SignIn.Clear(context);

        var passkey = Base64Url.IsValid(assertion.Id) ? await passkeys.FindAsync(Base64Url.DecodeFromChars(assertion.Id), cancellationToken) : null;
        var user = passkey is null ? null : await users.FindByIdAsync(passkey.UserId, cancellationToken);
        if (passkey is null || user is null || user.DisabledAt is not null)
        {
            return rejected;
        }

        VerifyAssertionResult result;
        try
        {
            result = await RelyingParty.For(context.Request).MakeAssertionAsync(new MakeAssertionParams
            {
                AssertionResponse = assertion,
                OriginalOptions = AssertionOptions.FromJson(challenge.State),
                StoredPublicKey = passkey.PublicKey,
                StoredSignatureCounter = (uint)passkey.SignCount,
                IsUserHandleOwnerOfCredentialIdCallback = (args, _) =>
                    Task.FromResult(args.UserHandle.AsSpan().SequenceEqual(user.Id.ToByteArray(bigEndian: true))),
            }, cancellationToken);
        }
        catch (Fido2VerificationException)
        {
            return rejected;
        }

        await passkeys.RecordUseAsync(passkey.Id, result.SignCount, time.GetUtcNow(), cancellationToken);
        await SessionCookie.SignInAsync(context, user);
        await audit.RecordAsync(new Actor(user.Id, Actors.AddressOf(context)), "sign_in", "passkey", cancellationToken);
        return Results.Ok(CurrentUser.From(user));
    }

    public static PasskeyView ToView(Passkey passkey) =>
        new(Base64Url.EncodeToString(passkey.Id), passkey.Name, passkey.CreatedAt, passkey.LastUsedAt);
}
