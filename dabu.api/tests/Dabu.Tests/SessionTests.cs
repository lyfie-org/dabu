using System.Net;
using Dabu.Tests.Support;

namespace Dabu.Tests;

public sealed class SessionTests : IAsyncDisposable
{
    private readonly DabuFactory factory = new();

    [Fact]
    public async Task SignInWorksWithTheRightPasswordInAnyLetterCase()
    {
        await factory.CreateClient().CreateFirstAccount();
        var client = factory.CreateClient();

        var signIn = await client.SignIn("ASHA");
        var me = await client.GetAsync("/api/v1/me", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Theory]
    [InlineData("asha", "wrong password here")]
    [InlineData("nobody", Requests.Password)]
    public async Task SignInIsRejectedForAWrongPasswordOrUnknownUser(string userName, string password)
    {
        await factory.CreateClient().CreateFirstAccount();

        var response = await factory.CreateClient().SignIn(userName, password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SignOutEndsTheSession()
    {
        var client = factory.CreateClient();
        await client.CreateFirstAccount();

        var signOut = await client.DeleteAsync("/api/v1/session", Requests.Cancellation);
        var me = await client.GetAsync("/api/v1/me", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, signOut.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpointsAnswerUnauthorizedInsteadOfRedirecting()
    {
        var client = factory.CreateClient(new() { AllowAutoRedirect = false });

        var me = await client.GetAsync("/api/v1/me", Requests.Cancellation);
        var unknown = await client.GetAsync("/api/v1/nothing-here", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
    }

    [Fact]
    public async Task SessionsAreListedWithTheCurrentOneMarked()
    {
        var laptop = factory.CreateClient();
        await laptop.CreateFirstAccount();
        await factory.CreateClient().SignIn("asha");

        var sessions = await (await laptop.GetAsync("/api/v1/sessions", Requests.Cancellation)).ReadAsync<List<SessionView>>();

        Assert.Equal(2, sessions.Count);
        Assert.Single(sessions, session => session.Current);
    }

    [Fact]
    public async Task SigningOutEverywhereElseEndsOtherSessionsOnly()
    {
        var laptop = factory.CreateClient();
        await laptop.CreateFirstAccount();
        var phone = factory.CreateClient();
        await phone.SignIn("asha");

        var ended = await laptop.DeleteAsync("/api/v1/sessions/others", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.OK, ended.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await laptop.GetAsync("/api/v1/me", Requests.Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.GetAsync("/api/v1/me", Requests.Cancellation)).StatusCode);
    }

    [Fact]
    public async Task EndingASessionByIdSignsThatDeviceOut()
    {
        var laptop = factory.CreateClient();
        await laptop.CreateFirstAccount();
        var phone = factory.CreateClient();
        await phone.SignIn("asha");
        var sessions = await (await laptop.GetAsync("/api/v1/sessions", Requests.Cancellation)).ReadAsync<List<SessionView>>();
        var phoneSession = sessions.Single(session => !session.Current);

        var ended = await laptop.DeleteAsync($"/api/v1/sessions/{phoneSession.Id}", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, ended.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.GetAsync("/api/v1/me", Requests.Cancellation)).StatusCode);
    }

    [Fact]
    public async Task SignInIsBlockedAfterFiveFailuresEvenWithTheRightPassword()
    {
        await factory.CreateClient().CreateFirstAccount();
        var client = factory.CreateClient();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await client.SignIn("asha", "wrong password here");
        }

        var blocked = await client.SignIn("asha");

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.NotNull(blocked.Headers.RetryAfter);
    }

    [Fact]
    public async Task ASuccessfulSignInClearsEarlierFailures()
    {
        await factory.CreateClient().CreateFirstAccount();
        var client = factory.CreateClient();
        for (var attempt = 0; attempt < 4; attempt++)
        {
            await client.SignIn("asha", "wrong password here");
        }

        await client.SignIn("asha");
        for (var attempt = 0; attempt < 4; attempt++)
        {
            await client.SignIn("asha", "wrong password here");
        }

        Assert.Equal(HttpStatusCode.OK, (await client.SignIn("asha")).StatusCode);
    }

    public ValueTask DisposeAsync() => factory.DisposeAsync();

    private sealed record SessionView(string Id, string? UserAgent, string? Address, DateTimeOffset CreatedAt, DateTimeOffset LastSeenAt, bool Current);
}
