using System.Net;
using System.Net.Http.Json;
using Dabu.Api.Security;
using Dabu.Tests.Support;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Dabu.Tests;

public sealed class ExternalSignInTests
{
    private const string Authority = "https://id.example.test";

    [Fact]
    public async Task WithoutConfigurationThereIsNoSingleSignOn()
    {
        await using var factory = new DabuFactory();
        var client = factory.CreateClient(new() { AllowAutoRedirect = false });

        var start = await client.GetAsync("/api/v1/session/oidc", Requests.Cancellation);
        var methods = await client.GetFromJsonAsync<Methods>("/api/v1/session/methods", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, start.StatusCode);
        Assert.Null(methods!.ExternalLogin);
    }

    [Fact]
    public async Task SignInStartsACodeFlowWithPkceAtTheProvider()
    {
        await using var factory = ConfiguredFactory();
        var client = factory.CreateClient(new() { AllowAutoRedirect = false });

        var start = await client.GetAsync("/api/v1/session/oidc", Requests.Cancellation);
        var location = start.Headers.Location!;
        var query = System.Web.HttpUtility.ParseQueryString(location.Query);
        var methods = await client.GetFromJsonAsync<Methods>("/api/v1/session/methods", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        Assert.Equal($"{Authority}/authorize", location.GetLeftPart(UriPartial.Path));
        Assert.Equal("code", query["response_type"]);
        Assert.NotEqual("form_post", query["response_mode"]);
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.Equal("openid", query["scope"]);
        Assert.EndsWith(ExternalSignIn.CallbackPath, query["redirect_uri"]);
        Assert.Equal("Authentik", methods!.ExternalLogin);
    }

    [Fact]
    public async Task LinkingNeedsThePassword()
    {
        await using var factory = ConfiguredFactory();
        var client = factory.CreateClient();
        await client.CreateFirstAccount();

        var refused = await client.PostAsJsonAsync("/api/v1/security/external/link", new { password = "not my password" }, Requests.Cancellation);
        var accepted = await client.PostAsJsonAsync("/api/v1/security/external/link", new { password = Requests.Password }, Requests.Cancellation);

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
        Assert.Contains(accepted.Headers.GetValues("Set-Cookie"), cookie => cookie.StartsWith("dabu_link=") && cookie.Contains("samesite=lax"));
    }

    [Fact]
    public async Task AnAuthorityWithoutAClientIdStopsTheServer()
    {
        await using var factory = new DabuFactory(("OIDC_AUTHORITY", Authority));

        Assert.ThrowsAny<Exception>(() => factory.CreateClient());
    }

    private static DabuFactory ConfiguredFactory() =>
        new(("OIDC_AUTHORITY", Authority), ("OIDC_CLIENT_ID", "dabu"), ("OIDC_NAME", "Authentik"))
        {
            TestServices = services => services.PostConfigure<OpenIdConnectOptions>(ExternalSignIn.OidcScheme, options =>
            {
                options.Configuration = new OpenIdConnectConfiguration
                {
                    Issuer = Authority,
                    AuthorizationEndpoint = $"{Authority}/authorize",
                    TokenEndpoint = $"{Authority}/token",
                };
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(options.Configuration);
            }),
        };

    private sealed record Methods(bool Passkeys, string? ExternalLogin);
}
