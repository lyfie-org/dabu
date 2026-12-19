using System.Net;
using System.Net.Http.Json;
using Dabu.Tests.Support;

namespace Dabu.Tests;

public sealed class SettingsTests : IAsyncDisposable
{
    private readonly DabuFactory factory = new();

    [Fact]
    public async Task NewUsersStartWithDefaults()
    {
        var client = factory.CreateClient();
        await client.CreateFirstAccount();

        var settings = await client.GetFromJsonAsync<Settings>("/api/v1/settings", Requests.Cancellation);

        Assert.Equal(new Settings(null, null, null, null, 1, 1), settings);
    }

    [Fact]
    public async Task SavedSettingsAreReadBack()
    {
        var client = factory.CreateClient();
        await client.CreateFirstAccount();
        var indian = new Settings("en-IN", "INR", "dmy", 1, 25, 4);

        var saved = await client.PutAsJsonAsync("/api/v1/settings", indian, Requests.Cancellation);
        var settings = await client.GetFromJsonAsync<Settings>("/api/v1/settings", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(indian, settings);
    }

    [Theory]
    [InlineData("en-IN", "rupees", null, 1, 1)]
    [InlineData("en-IN", "INR", "yyyy", 1, 1)]
    [InlineData("en-IN", "INR", null, 31, 1)]
    [InlineData("en-IN", "INR", null, 1, 13)]
    [InlineData("not a locale", "INR", null, 1, 1)]
    public async Task InvalidSettingsAreRejected(string locale, string currency, string? dateFormat, int monthStartDay, int financialYearStartMonth)
    {
        var client = factory.CreateClient();
        await client.CreateFirstAccount();

        var response = await client.PutAsJsonAsync(
            "/api/v1/settings",
            new Settings(locale, currency, dateFormat, null, monthStartDay, financialYearStartMonth),
            Requests.Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task EachPersonHasTheirOwnSettings()
    {
        var admin = factory.CreateClient();
        await admin.CreateFirstAccount();
        await admin.CreateMember("ravi");
        var member = factory.CreateClient();
        await member.SignIn("ravi");

        await admin.PutAsJsonAsync("/api/v1/settings", new Settings("en-IN", "INR", null, null, 1, 4), Requests.Cancellation);
        var memberSettings = await member.GetFromJsonAsync<Settings>("/api/v1/settings", Requests.Cancellation);

        Assert.Null(memberSettings!.BaseCurrency);
    }

    public ValueTask DisposeAsync() => factory.DisposeAsync();

    private sealed record Settings(
        string? Locale,
        string? BaseCurrency,
        string? DateFormat,
        int? WeekStart,
        int MonthStartDay,
        int FinancialYearStartMonth);
}
