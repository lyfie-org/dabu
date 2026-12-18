using Dabu.Core.Users;
using Dabu.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace Dabu.Tests;

public sealed class UserStoreTests : IAsyncDisposable
{
    private readonly DabuFactory factory = new();

    [Fact]
    public async Task AUserRoundTripsWithIdAndTimestampIntact()
    {
        var users = factory.Services.GetRequiredService<IUserStore>();
        var createdAt = DateTimeOffset.FromUnixTimeMilliseconds(1_765_000_000_123);
        var user = new User(Guid.CreateVersion7(createdAt), "ravi", "Ravi", "hash", createdAt);

        await users.TryCreateFirstAsync(user, TestContext.Current.CancellationToken);
        var loaded = await users.FindByIdAsync(user.Id, TestContext.Current.CancellationToken);

        Assert.Equal(user, loaded);
    }

    public ValueTask DisposeAsync() => factory.DisposeAsync();
}
