using System.Net;
using System.Net.Http.Json;
using Dabu.Tests.Support;

namespace Dabu.Tests;

public sealed class SetupTests : IAsyncDisposable
{
    private readonly DabuFactory factory = new();

    [Fact]
    public async Task SetupIsRequiredOnAFreshServer()
    {
        var status = await factory.CreateClient().GetFromJsonAsync<SetupStatus>("/api/v1/setup", TestContext.Current.CancellationToken);

        Assert.True(status!.Required);
    }

    [Fact]
    public async Task SetupCreatesTheFirstAccountAndSignsIn()
    {
        var client = factory.CreateClient();

        var created = await client.CreateFirstAccount();
        var me = await client.GetFromJsonAsync<CurrentUser>("/api/v1/me", TestContext.Current.CancellationToken);
        var status = await client.GetFromJsonAsync<SetupStatus>("/api/v1/setup", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("asha", me!.UserName);
        Assert.Equal("Asha", me.DisplayName);
        Assert.False(status!.Required);
    }

    [Fact]
    public async Task SetupIsRefusedOnceAnAccountExists()
    {
        await factory.CreateClient().CreateFirstAccount();

        var second = await factory.CreateClient().CreateFirstAccount(userName: "intruder");

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task ConcurrentSetupCreatesExactlyOneAccount()
    {
        var attempts = Enumerable.Range(0, 8).Select(index => factory.CreateClient().CreateFirstAccount(userName: $"user{index}"));

        var responses = await Task.WhenAll(attempts);

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.All(responses.Where(response => response.StatusCode != HttpStatusCode.Created),
            response => Assert.Equal(HttpStatusCode.Conflict, response.StatusCode));
    }

    [Theory]
    [InlineData("ab", Requests.Password)]
    [InlineData("has space", Requests.Password)]
    [InlineData("asha", "short")]
    public async Task SetupRejectsInvalidUserNamesAndShortPasswords(string userName, string password)
    {
        var response = await factory.CreateClient().CreateFirstAccount(userName, password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    public ValueTask DisposeAsync() => factory.DisposeAsync();

    private sealed record SetupStatus(bool Required);

    private sealed record CurrentUser(Guid Id, string UserName, string DisplayName);
}
