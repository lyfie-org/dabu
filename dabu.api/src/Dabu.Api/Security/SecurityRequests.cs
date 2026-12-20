using System.ComponentModel.DataAnnotations;
using Fido2NetLib;

namespace Dabu.Api.Security;

public sealed record PasswordRequest([Required] string Password);

public sealed record CodeRequest([Required, StringLength(32)] string Code);

public sealed record NewPasskeyRequest(
    [Required, StringLength(64, MinimumLength = 1)] string Name,
    [Required] AuthenticatorAttestationRawResponse Credential);

public sealed record TotpSetup(string Secret, string Uri);

public sealed record RecoveryCodeList(IReadOnlyList<string> Codes);

public sealed record SecondFactorRequired(string SecondFactor);

public sealed record PasskeyView(string Id, string Name, DateTimeOffset CreatedAt, DateTimeOffset? LastUsedAt);

public sealed record ExternalLoginView(string Name, bool Linked);

public sealed record SecurityOverview(
    bool TotpEnabled,
    int RecoveryCodesLeft,
    bool PasskeysSupported,
    IReadOnlyList<PasskeyView> Passkeys,
    ExternalLoginView? ExternalLogin);

public sealed record SignInMethods(bool Passkeys, string? ExternalLogin);
