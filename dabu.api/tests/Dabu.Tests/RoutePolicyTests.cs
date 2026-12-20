using Dabu.Tests.Support;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Dabu.Tests;

public sealed class RoutePolicyTests : IAsyncDisposable
{
    private readonly DabuFactory factory = new();

    [Fact]
    public void OnlyTheseRoutesAllowAnonymousAccess()
    {
        string[] expected =
        [
            "GET /api/v1/session/methods",
            "GET /api/v1/session/oidc",
            "GET /api/v1/session/oidc/complete",
            "GET /api/v1/setup",
            "GET /health",
            "GET,HEAD {*path:nonfile}",
            "POST /api/v1/session",
            "POST /api/v1/session/passkey",
            "POST /api/v1/session/passkey/options",
            "POST /api/v1/session/second-factor",
            "POST /api/v1/setup",
        ];

        var anonymous = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(Describe)
            .Order(StringComparer.Ordinal);

        Assert.Equal(expected, anonymous);
    }

    private static string Describe(RouteEndpoint endpoint)
    {
        var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["*"];
        return $"{string.Join(',', methods)} {endpoint.RoutePattern.RawText}";
    }

    public ValueTask DisposeAsync() => factory.DisposeAsync();
}
