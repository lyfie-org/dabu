using System.Net;
using System.Net.Http.Json;
using System.Text;
using Dabu.Api.Rates;
using Dabu.Core.Money;
using Dabu.Tests.Support;
using Microsoft.Extensions.Configuration;

namespace Dabu.Tests;

public sealed class RateApiTests : IAsyncDisposable
{
    private readonly DabuFactory factory = new();

    [Fact]
    public async Task TheFetcherStoresTheLatestRatesAndSkipsUnknownCurrencies()
    {
        using var data = new DataServices();
        var source = new FakeSource("""{"amount":1.0,"base":"EUR","date":"2026-12-17","rates":{"INR":98.864,"USD":1.0412,"XYZ":2.5}}""");
        var settings = new RateSourceSettings(new Uri("https://rates.example.test/v1/"));
        var fetcher = new RateFetcher(new HttpClient(source), data.Get<IRateStore>(), settings);

        await fetcher.RunAsync(Requests.Cancellation);
        var stored = await data.Get<IRateStore>().LatestAsync(new DateOnly(2026, 12, 18), Requests.Cancellation);

        Assert.Equal(new Uri("https://rates.example.test/v1/latest"), source.Requested);
        Assert.Equal(["INR", "USD"], stored.Select(rate => rate.Quote).Order());
        Assert.Equal(98.864m, stored.Single(rate => rate.Quote == "INR").Rate);
    }

    [Theory]
    [InlineData("ftp://rates.example.test")]
    [InlineData("not an address")]
    public void AnUnusableRateAddressStopsTheServer(string address)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection([new("RATES_URL", address)]).Build();

        Assert.ThrowsAny<Exception>(() => RateSourceSettings.From(configuration));
    }

    [Fact]
    public void FrankfurterIsTheDefaultSource()
    {
        var settings = RateSourceSettings.From(new ConfigurationBuilder().Build());

        Assert.Equal("https://api.frankfurter.dev/v1/", settings.Address.ToString());
    }

    [Fact]
    public async Task NetWorthConvertsWithManualRatesAndExcludesCurrenciesWithoutOne()
    {
        var client = await SignedInAsync();
        await AccountAsync(client, "Savings", "INR", "100000.00", "bank");
        await AccountAsync(client, "Dollars", "USD", "100.00", "bank");
        await AccountAsync(client, "Car loan", "INR", "-50000.00", "loan");
        await AccountAsync(client, "Dirhams", "AED", "500.00", "bank");
        var saved = await client.PostAsJsonAsync("/api/v1/rates", new { @base = "USD", quote = "INR", on = "2026-12-01", rate = "84.25" }, Requests.Cancellation);

        var worth = await client.GetFromJsonAsync<Worth>("/api/v1/net-worth?currency=INR&on=2026-12-17", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(new Sum("108425.00", "INR"), worth!.Assets);
        Assert.Equal(new Sum("-50000.00", "INR"), worth.Liabilities);
        Assert.Equal(new Sum("58425.00", "INR"), worth.Total);
        Assert.Equal(["AED"], worth.MissingRates);
        Assert.Null(worth.Accounts.Single(account => account.Name == "Dirhams").Converted);
    }

    [Fact]
    public async Task TheRateListShowsWhichCurrenciesStillNeedARate()
    {
        var client = await SignedInAsync();
        await AccountAsync(client, "Savings", "INR", null, "bank");
        await AccountAsync(client, "Dollars", "USD", null, "bank");
        await AccountAsync(client, "Dirhams", "AED", null, "bank");
        await client.PostAsJsonAsync("/api/v1/rates", new { @base = "INR", quote = "USD", on = "2026-12-01", rate = "0.0119" }, Requests.Cancellation);

        var rates = await client.GetFromJsonAsync<RateList>("/api/v1/rates?to=INR&on=2026-12-17", Requests.Cancellation);

        Assert.Equal(["AED", "USD"], rates!.Currencies.Select(item => item.Currency));
        Assert.Null(rates.Currencies[0].Rate);
        Assert.Equal("manual", rates.Currencies[1].Rate!.Source);
    }

    [Theory]
    [InlineData("USD", "USD", "1")]
    [InlineData("USD", "INR", "0")]
    [InlineData("USD", "INR", "-84")]
    [InlineData("USD", "XAU", "1")]
    [InlineData("USD", "INR", "84.123456789012")]
    public async Task UnusableManualRatesAreRefused(string fromCurrency, string toCurrency, string rate)
    {
        var client = await SignedInAsync();

        var response = await client.PostAsJsonAsync("/api/v1/rates", new { @base = fromCurrency, quote = toCurrency, on = "2026-12-01", rate }, Requests.Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AManualRateCanBeRemoved()
    {
        var client = await SignedInAsync();
        await client.PostAsJsonAsync("/api/v1/rates", new { @base = "AED", quote = "INR", on = "2026-12-01", rate = "23.1" }, Requests.Cancellation);

        var removed = await client.DeleteAsync("/api/v1/rates/manual?base=AED&quote=INR&on=2026-12-01", Requests.Cancellation);
        var again = await client.DeleteAsync("/api/v1/rates/manual?base=AED&quote=INR&on=2026-12-01", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
    }

    [Fact]
    public async Task HoldingsAddToAnInvestmentAccountsWorth()
    {
        var client = await SignedInAsync();
        var funds = await AccountAsync(client, "Mutual funds", "INR", "1000.00", "investment");
        var holdingId = Guid.CreateVersion7();

        var saved = await client.PutAsJsonAsync(
            $"/api/v1/accounts/{funds}/holdings/{holdingId}",
            new { name = "Index fund", quantity = "12.345", price = "1234.5678", pricedOn = "2026-12-16" },
            Requests.Cancellation);
        var holdings = await client.GetFromJsonAsync<List<HoldingView>>($"/api/v1/accounts/{funds}/holdings", Requests.Cancellation);
        var worth = await client.GetFromJsonAsync<Worth>("/api/v1/net-worth?currency=INR", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(new Sum("15240.74", "INR"), Assert.Single(holdings!).Value);
        Assert.Equal(new Sum("16240.74", "INR"), worth!.Total);
    }

    [Fact]
    public async Task OtherPeopleCannotTouchHoldingsInAccountsTheyCannotSee()
    {
        var asha = await SignedInAsync();
        var funds = await AccountAsync(asha, "Mutual funds", "INR", null, "investment");
        await asha.CreateMember("ravi");
        var ravi = factory.CreateClient();
        await ravi.SignIn("ravi");

        var read = await ravi.GetAsync($"/api/v1/accounts/{funds}/holdings", Requests.Cancellation);
        var write = await ravi.PutAsJsonAsync(
            $"/api/v1/accounts/{funds}/holdings/{Guid.CreateVersion7()}",
            new { name = "Sneaky", quantity = "1", price = "1", pricedOn = "2026-12-16" },
            Requests.Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, write.StatusCode);
    }

    public ValueTask DisposeAsync() => factory.DisposeAsync();

    private async Task<HttpClient> SignedInAsync()
    {
        var client = factory.CreateClient();
        await client.CreateFirstAccount();
        return client;
    }

    private static async Task<Guid> AccountAsync(HttpClient client, string name, string currency, string? openingBalance, string kind)
    {
        var id = Guid.CreateVersion7();
        var response = await client.PostAsJsonAsync(
            "/api/v1/accounts",
            new { id, name, kind, currency, openingBalance, openingOn = "2026-11-30" },
            Requests.Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return id;
    }

    private sealed class FakeSource(string body) : HttpMessageHandler
    {
        public Uri? Requested { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requested = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    private sealed record Sum(string Amount, string Currency);

    private sealed record Line(string Name, Sum? Converted);

    private sealed record Worth(List<Line> Accounts, Sum Assets, Sum Liabilities, Sum Total, List<string> MissingRates);

    private sealed record RateItem(string Source);

    private sealed record CurrencyRate(string Currency, RateItem? Rate);

    private sealed record RateList(List<CurrencyRate> Currencies);

    private sealed record HoldingView(string Name, Sum Value);
}
