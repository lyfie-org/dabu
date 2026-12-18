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

        var signIn = await client.SignIn("ASHA", Requests.Password);
        var me = await client.GetAsync("/api/v1/me", TestContext.Current.CancellationToken);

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

        var signOut = await client.DeleteAsync("/api/v1/session", TestContext.Current.CancellationToken);
        var me = await client.GetAsync("/api/v1/me", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, signOut.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpointsAnswerUnauthorizedInsteadOfRedirecting()
    {
        var client = factory.CreateClient(new() { AllowAutoRedirect = false });

        var me = await client.GetAsync("/api/v1/me", TestContext.Current.CancellationToken);
        var unknown = await client.GetAsync("/api/v1/nothing-here", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
    }

    public ValueTask DisposeAsync() => factory.DisposeAsync();
}
