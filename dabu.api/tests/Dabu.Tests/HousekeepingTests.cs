using System.Security.Claims;
using Dabu.Core.Audit;
using Dabu.Core.Jobs;
using Dabu.Core.Users;
using Dabu.Data.Users;
using Dabu.Tests.Support;
using Microsoft.AspNetCore.Authentication;

namespace Dabu.Tests;

public sealed class HousekeepingTests : IDisposable
{
    private readonly DataServices data = new();

    [Fact]
    public async Task ExpiredSessionsAreRemovedAndLiveOnesKept()
    {
        var user = await CreateUserAsync();
        var sessions = data.Get<SqliteSessionStore>();
        await sessions.StoreAsync(Ticket(user, data.Time.GetUtcNow().AddDays(1)), Requests.Cancellation);
        await sessions.StoreAsync(Ticket(user, data.Time.GetUtcNow().AddDays(30)), Requests.Cancellation);

        data.Time.Advance(TimeSpan.FromDays(2));
        await data.Get<IHousekeeping>().RemoveExpiredAsync(Requests.Cancellation);

        Assert.Single(await sessions.ListAsync(user.Id, Requests.Cancellation));
    }

    private async Task<User> CreateUserAsync()
    {
        var now = data.Time.GetUtcNow();
        var user = new User(Guid.CreateVersion7(now), Guid.CreateVersion7(now), "asha", "Asha", "hash", UserRole.Admin, now, null);
        await data.Get<IUserStore>().TryCreateFirstAsync(user, "Home", new Actor(user.Id, null), Requests.Cancellation);
        return user;
    }

    private static AuthenticationTicket Ticket(User user, DateTimeOffset expiresAt)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())], "test"));
        return new AuthenticationTicket(principal, new AuthenticationProperties { ExpiresUtc = expiresAt }, "test");
    }

    public void Dispose() => data.Dispose();
}
