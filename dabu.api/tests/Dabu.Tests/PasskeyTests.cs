using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dabu.Tests.Support;

namespace Dabu.Tests;

public sealed class PasskeyTests : IAsyncDisposable
{
    private readonly DabuFactory factory = new();

    [Fact]
    public async Task RegistrationOptionsNameThisServerAndTheUser()
    {
        var client = factory.CreateClient();
        await client.CreateFirstAccount();

        var response = await client.PostAsJsonAsync("/api/v1/security/passkeys/options", new { password = Requests.Password }, Requests.Cancellation);
        using var options = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Requests.Cancellation));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("localhost", options.RootElement.GetProperty("rp").GetProperty("id").GetString());
        Assert.Equal("asha", options.RootElement.GetProperty("user").GetProperty("name").GetString());
        Assert.Equal("required", options.RootElement.GetProperty("authenticatorSelection").GetProperty("residentKey").GetString());
    }

    [Fact]
    public async Task AddingAPasskeyNeedsThePassword()
    {
        var client = factory.CreateClient();
        await client.CreateFirstAccount();

        var response = await client.PostAsJsonAsync("/api/v1/security/passkeys/options", new { password = "not my password" }, Requests.Cancellation);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task PasskeysAreRefusedWithoutASecureConnection()
    {
        await factory.CreateClient().CreateFirstAccount();
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Host = "dabu.lan";

        var options = await client.PostAsync("/api/v1/session/passkey/options", null, Requests.Cancellation);
        var methods = await client.GetFromJsonAsync<Methods>("/api/v1/session/methods", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, options.StatusCode);
        Assert.False(methods!.Passkeys);
    }

    [Fact]
    public async Task SignInWithoutStartingTheCeremonyIsRefused()
    {
        await factory.CreateClient().CreateFirstAccount();

        var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/v1/session/passkey",
            new
            {
                id = "AAAA",
                rawId = "AAAA",
                type = "public-key",
                response = new { clientDataJSON = "AAAA", authenticatorData = "AAAA", signature = "AAAA" },
                clientExtensionResults = new { },
            },
            Requests.Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RemovingAnUnknownPasskeyIsNotFound()
    {
        var client = factory.CreateClient();
        await client.CreateFirstAccount();

        var response = await client.PostAsJsonAsync("/api/v1/security/passkeys/AAAA/remove", new { password = Requests.Password }, Requests.Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    public ValueTask DisposeAsync() => factory.DisposeAsync();

    private sealed record Methods(bool Passkeys, string? ExternalLogin);
}
