using Dabu.Api.Hosting;

namespace Dabu.Api.Rates;

public sealed record RateSourceSettings(Uri Address)
{
    private const string Frankfurter = "https://api.frankfurter.dev/v1/";

    public static RateSourceSettings From(IConfiguration configuration)
    {
        var configured = configuration["RATES_URL"] ?? Frankfurter;
        if (!Uri.TryCreate(configured.EndsWith('/') ? configured : $"{configured}/", UriKind.Absolute, out var address)
            || (address.Scheme != Uri.UriSchemeHttps && address.Scheme != Uri.UriSchemeHttp))
        {
            throw new StartupRefusedException($"DABU_RATES_URL is \"{configured}\", which is not an http or https address.");
        }

        return new RateSourceSettings(address);
    }
}
