using System.Net;
using System.Net.Http.Json;
using Dabu.Tests.Support;

namespace Dabu.Tests;

public sealed class SecurityTests
{
    [Theory]
    [InlineData("/")]
    [InlineData("/health")]
    [InlineData("/api/v1/me")]
    public async Task EveryResponseCarriesAStrictContentSecurityPolicy(string path)
    {
        await using var factory = new DabuFactory();

        var response = await factory.CreateClient().GetAsync(path, Requests.Cancellation);
        var policy = string.Join(' ', response.Headers.GetValues("Content-Security-Policy"));

        Assert.Contains("default-src 'self'", policy);
        Assert.Contains("frame-ancestors 'none'", policy);
        Assert.DoesNotContain("unsafe-inline", policy);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task ForwardedAddressesAreUsedOnlyFromTrustedProxies()
    {
        await using var trusted = new DabuFactory(("TRUSTED_PROXIES", "10.0.0.0/8")) { RemoteAddress = IPAddress.Parse("10.0.0.5") };
        await using var untrusted = new DabuFactory { RemoteAddress = IPAddress.Parse("10.0.0.5") };

        Assert.Equal("203.0.113.7", await SessionAddressAsync(trusted));
        Assert.Equal("10.0.0.5", await SessionAddressAsync(untrusted));
    }

    [Fact]
    public async Task IPv4AddressesAreShownWithoutTheIPv6Prefix()
    {
        await using var factory = new DabuFactory { RemoteAddress = IPAddress.Parse("::ffff:192.168.1.20") };

        Assert.Equal("192.168.1.20", await SessionAddressAsync(factory));
    }

    [Fact]
    public async Task AnInvalidTrustedProxySettingStopsTheServer()
    {
        await using var factory = new DabuFactory(("TRUSTED_PROXIES", "my-proxy"));

        Assert.ThrowsAny<Exception>(() => factory.CreateClient());
    }

    private static async Task<string?> SessionAddressAsync(DabuFactory factory)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.7");
        await client.CreateFirstAccount();
        var sessions = await client.GetFromJsonAsync<List<SessionView>>("/api/v1/sessions", Requests.Cancellation);
        return sessions!.Single().Address;
    }

    private sealed record SessionView(string Id, string? Address);
}
