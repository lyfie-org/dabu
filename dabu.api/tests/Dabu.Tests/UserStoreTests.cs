using Dabu.Core.Audit;
using Dabu.Core.Users;
using Dabu.Tests.Support;

namespace Dabu.Tests;

public sealed class UserStoreTests : IDisposable
{
    private readonly DataServices data = new();

    [Fact]
    public async Task AUserRoundTripsWithIdsRoleAndTimestampIntact()
    {
        var users = data.Get<IUserStore>();
        var createdAt = DateTimeOffset.FromUnixTimeMilliseconds(1_765_000_000_123);
        var user = new User(Guid.CreateVersion7(createdAt), Guid.CreateVersion7(createdAt), "ravi", "Ravi", "hash", UserRole.Admin, createdAt, null);

        await users.TryCreateFirstAsync(user, "Home", new Actor(user.Id, null), Requests.Cancellation);
        var loaded = await users.FindByIdAsync(user.Id, Requests.Cancellation);

        Assert.Equal(user, loaded);
    }

    public void Dispose() => data.Dispose();
}
