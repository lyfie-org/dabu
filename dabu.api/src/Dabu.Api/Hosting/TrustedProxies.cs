using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace Dabu.Api.Hosting;

public static class TrustedProxies
{
    public static void AddTrustedProxies(this IServiceCollection services, IConfiguration configuration)
    {
        var entries = (configuration["TRUSTED_PROXIES"] ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            foreach (var entry in entries)
            {
                Trust(options, entry);
            }
        });
    }

    private static void Trust(ForwardedHeadersOptions options, string entry)
    {
        if (entry.Contains('/') && System.Net.IPNetwork.TryParse(entry, out var network))
        {
            options.KnownIPNetworks.Add(network);
            return;
        }

        if (IPAddress.TryParse(entry, out var address))
        {
            options.KnownProxies.Add(address);
            return;
        }

        throw new StartupRefusedException(
            $"DABU_TRUSTED_PROXIES contains \"{entry}\", which is not an IP address or a network such as 172.16.0.0/12.");
    }
}
