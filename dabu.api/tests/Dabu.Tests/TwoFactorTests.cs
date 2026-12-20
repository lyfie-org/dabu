using System.Net;
using System.Net.Http.Json;
using Dabu.Core.Security;
using Dabu.Tests.Support;

namespace Dabu.Tests;

public sealed class TwoFactorTests : IAsyncDisposable
{
    private readonly DabuFactory factory = new();

    [Fact]
    public async Task TurningOnTwoStepSignInNeedsThePassword()
    {
        var client = factory.CreateClient();
        await client.CreateFirstAccount();

        var response = await client.PostAsJsonAsync("/api/v1/security/totp", new { password = "not my password" }, Requests.Cancellation);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ConfirmingWithAWrongCodeLeavesItOff()
    {
        var client = factory.CreateClient();
        await client.CreateFirstAccount();
        await client.PostAsJsonAsync("/api/v1/security/totp", new { password = Requests.Password }, Requests.Cancellation);

        var response = await client.PostAsJsonAsync("/api/v1/security/totp/confirm", new { code = "000000" }, Requests.Cancellation);
        var overview = await client.GetFromJsonAsync<Overview>("/api/v1/security", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(overview!.TotpEnabled);
    }

    [Fact]
    public async Task TurningItOnGivesTenRecoveryCodes()
    {
        var client = factory.CreateClient();
        await client.CreateFirstAccount();

        var (_, codes) = await EnableTotpAsync(client);
        var overview = await client.GetFromJsonAsync<Overview>("/api/v1/security", Requests.Cancellation);

        Assert.Equal(RecoveryCodes.Count, codes.Count);
        Assert.True(overview!.TotpEnabled);
        Assert.Equal(RecoveryCodes.Count, overview.RecoveryCodesLeft);
    }

    [Fact]
    public async Task SignInAsksForACodeAfterThePassword()
    {
        var admin = factory.CreateClient();
        await admin.CreateFirstAccount();
        var (secret, _) = await EnableTotpAsync(admin);
        var client = factory.CreateClient();

        var password = await client.SignIn("asha");
        var meBeforeCode = await client.GetAsync("/api/v1/me", Requests.Cancellation);
        var code = await client.SecondFactor(CurrentCode(secret, offsetSteps: 1));
        var meAfterCode = await client.GetAsync("/api/v1/me", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.Accepted, password.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, meBeforeCode.StatusCode);
        Assert.Equal(HttpStatusCode.OK, code.StatusCode);
        Assert.Equal(HttpStatusCode.OK, meAfterCode.StatusCode);
    }

    [Fact]
    public async Task ACodeCannotBeUsedTwice()
    {
        var admin = factory.CreateClient();
        await admin.CreateFirstAccount();
        var (secret, _) = await EnableTotpAsync(admin);
        var code = CurrentCode(secret, offsetSteps: 1);

        var first = factory.CreateClient();
        await first.SignIn("asha");
        var firstUse = await first.SecondFactor(code);
        var second = factory.CreateClient();
        await second.SignIn("asha");
        var replay = await second.SecondFactor(code);

        Assert.Equal(HttpStatusCode.OK, firstUse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
    }

    [Fact]
    public async Task ARecoveryCodeWorksOnce()
    {
        var admin = factory.CreateClient();
        await admin.CreateFirstAccount();
        var (_, codes) = await EnableTotpAsync(admin);

        var first = factory.CreateClient();
        await first.SignIn("asha");
        var firstUse = await first.SecondFactor(codes[0].ToUpperInvariant());
        var second = factory.CreateClient();
        await second.SignIn("asha");
        var reuse = await second.SecondFactor(codes[0]);
        var overview = await admin.GetFromJsonAsync<Overview>("/api/v1/security", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.OK, firstUse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
        Assert.Equal(RecoveryCodes.Count - 1, overview!.RecoveryCodesLeft);
    }

    [Fact]
    public async Task FiveWrongCodesEndTheSignIn()
    {
        var admin = factory.CreateClient();
        await admin.CreateFirstAccount();
        var (secret, _) = await EnableTotpAsync(admin);
        var client = factory.CreateClient();
        await client.SignIn("asha");

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await client.SecondFactor("000000");
        }

        var rightCodeTooLate = await client.SecondFactor(CurrentCode(secret, offsetSteps: 1));
        var problem = await rightCodeTooLate.ReadAsync<Problem>();

        Assert.Equal(HttpStatusCode.Unauthorized, rightCodeTooLate.StatusCode);
        Assert.Contains("expired", problem.Detail);
    }

    [Fact]
    public async Task ACodeWithoutAPasswordFirstIsRefused()
    {
        await factory.CreateClient().CreateFirstAccount();

        var response = await factory.CreateClient().SecondFactor("123456");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task TurningItOffMeansThePasswordIsEnoughAgain()
    {
        var admin = factory.CreateClient();
        await admin.CreateFirstAccount();
        await EnableTotpAsync(admin);

        var disabled = await admin.PostAsJsonAsync("/api/v1/security/totp/disable", new { password = Requests.Password }, Requests.Cancellation);
        var signIn = await factory.CreateClient().SignIn("asha");

        Assert.Equal(HttpStatusCode.NoContent, disabled.StatusCode);
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
    }

    [Fact]
    public async Task NewRecoveryCodesReplaceTheOldOnes()
    {
        var admin = factory.CreateClient();
        await admin.CreateFirstAccount();
        var (_, oldCodes) = await EnableTotpAsync(admin);

        var replaced = await admin.PostAsJsonAsync("/api/v1/security/recovery-codes", new { password = Requests.Password }, Requests.Cancellation);
        var client = factory.CreateClient();
        await client.SignIn("asha");
        var oldCode = await client.SecondFactor(oldCodes[0]);

        Assert.Equal(HttpStatusCode.OK, replaced.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, oldCode.StatusCode);
    }

    public ValueTask DisposeAsync() => factory.DisposeAsync();

    private static async Task<(byte[] Secret, List<string> Codes)> EnableTotpAsync(HttpClient client)
    {
        var setup = await (await client.PostAsJsonAsync("/api/v1/security/totp", new { password = Requests.Password }, Requests.Cancellation))
            .ReadAsync<TotpSetup>();
        var secret = FromBase32(setup.Secret);
        var confirmed = await client.PostAsJsonAsync("/api/v1/security/totp/confirm", new { code = CurrentCode(secret, 0) }, Requests.Cancellation);
        return (secret, (await confirmed.ReadAsync<CodeList>()).Codes);
    }

    private static string CurrentCode(byte[] secret, int offsetSteps) =>
        Totp.CodeAt(secret, Totp.StepAt(DateTimeOffset.UtcNow) + offsetSteps);

    private static byte[] FromBase32(string text)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bytes = new List<byte>();
        var buffer = 0;
        var bits = 0;
        foreach (var character in text)
        {
            buffer = (buffer << 5) | alphabet.IndexOf(character);
            bits += 5;
            if (bits >= 8)
            {
                bytes.Add((byte)(buffer >> (bits - 8)));
                bits -= 8;
            }
        }

        return [.. bytes];
    }

    private sealed record TotpSetup(string Secret, string Uri);

    private sealed record CodeList(List<string> Codes);

    private sealed record Overview(bool TotpEnabled, int RecoveryCodesLeft);

    private sealed record Problem(string Detail);
}
