using System.Net.Http.Headers;
using Dabu.Core.Jobs;
using Dabu.Core.Money;

namespace Dabu.Api.Rates;

public sealed class RateFetcher(HttpClient http, IRateStore rates, RateSourceSettings settings) : IJobHandler
{
    public const string JobKind = "exchange-rates";

    public string Kind => JobKind;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(settings.Address, "latest"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("Dabu", null));

        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var latest = await response.Content.ReadFromJsonAsync<LatestRates>(cancellationToken)
            ?? throw new InvalidOperationException("The rate source answered with an empty document.");

        var known = latest.Rates
            .Where(rate => rate.Value > 0 && Currencies.TryFind(rate.Key, out _) && Currencies.TryFind(latest.Base, out _))
            .Select(rate => new ExchangeRate(latest.Base, rate.Key, latest.Date, rate.Value, RateSource.Fetched))
            .ToList();
        await rates.SaveFetchedAsync(known, cancellationToken);
    }

    private sealed record LatestRates(string Base, DateOnly Date, Dictionary<string, decimal> Rates);
}
