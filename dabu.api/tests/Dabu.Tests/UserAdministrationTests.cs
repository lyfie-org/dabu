using System.Net;
using Dabu.Tests.Support;

namespace Dabu.Tests;

public sealed class UserAdministrationTests : IAsyncDisposable
{
    private readonly DabuFactory factory = new();

    [Fact]
    public async Task TheFirstAccountIsAnAdministrator()
    {
        var admin = factory.CreateClient();
        var created = await (await admin.CreateFirstAccount()).ReadAsync<CurrentUser>();

        Assert.Equal("admin", created.Role);
    }

    [Fact]
    public async Task AnAdministratorAddsMembersToTheHousehold()
    {
        var admin = factory.CreateClient();
        await admin.CreateFirstAccount();

        var created = await admin.CreateMember("ravi");
        var members = await (await admin.GetAsync("/api/v1/users", Requests.Cancellation)).ReadAsync<List<HouseholdMember>>();

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(["asha", "ravi"], members.Select(member => member.UserName));
        Assert.Equal("member", members[1].Role);
    }

    [Fact]
    public async Task UserNamesAreUniqueRegardlessOfCase()
    {
        var admin = factory.CreateClient();
        await admin.CreateFirstAccount();

        var duplicate = await admin.CreateMember("ASHA");

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Fact]
    public async Task MembersCannotUseAdministrationEndpoints()
    {
        var admin = factory.CreateClient();
        await admin.CreateFirstAccount();
        await admin.CreateMember("ravi");
        var member = factory.CreateClient();
        await member.SignIn("ravi");

        var list = await member.GetAsync("/api/v1/users", Requests.Cancellation);
        var create = await member.CreateMember("intruder");

        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public async Task DisablingAMemberEndsTheirSessionsAndBlocksSignIn()
    {
        var admin = factory.CreateClient();
        await admin.CreateFirstAccount();
        var ravi = await (await admin.CreateMember("ravi")).ReadAsync<HouseholdMember>();
        var member = factory.CreateClient();
        await member.SignIn("ravi");

        var disabled = await admin.PostAsync($"/api/v1/users/{ravi.Id}/disable", null, Requests.Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, disabled.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await member.GetAsync("/api/v1/me", Requests.Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().SignIn("ravi")).StatusCode);
    }

    [Fact]
    public async Task AnEnabledMemberCanSignInAgain()
    {
        var admin = factory.CreateClient();
        await admin.CreateFirstAccount();
        var ravi = await (await admin.CreateMember("ravi")).ReadAsync<HouseholdMember>();
        await admin.PostAsync($"/api/v1/users/{ravi.Id}/disable", null, Requests.Cancellation);

        await admin.PostAsync($"/api/v1/users/{ravi.Id}/enable", null, Requests.Cancellation);

        Assert.Equal(HttpStatusCode.OK, (await factory.CreateClient().SignIn("ravi")).StatusCode);
    }

    [Fact]
    public async Task AnAdministratorCannotDisableThemselves()
    {
        var admin = factory.CreateClient();
        var me = await (await admin.CreateFirstAccount()).ReadAsync<CurrentUser>();

        var response = await admin.PostAsync($"/api/v1/users/{me.Id}/disable", null, Requests.Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    public ValueTask DisposeAsync() => factory.DisposeAsync();

    private sealed record CurrentUser(Guid Id, string UserName, string DisplayName, string Role);

    private sealed record HouseholdMember(Guid Id, string UserName, string DisplayName, string Role, bool Disabled);
}
