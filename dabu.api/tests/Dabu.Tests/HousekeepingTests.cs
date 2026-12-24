using System.Security.Claims;
using Dabu.Core.Audit;
using Dabu.Core.Imports;
using Dabu.Core.Jobs;
using Dabu.Core.Users;
using Dabu.Data;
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

    [Fact]
    public async Task UploadsNeverImportedAreRemovedAfterADay()
    {
        var user = await CreateUserAsync();
        var imports = data.Get<IImportStore>();
        var blobFolder = data.Get<DataDirectory>().BlobFolder;
        await imports.SaveFileAsync(File(user, "a1", data.Time.GetUtcNow()), [1, 2, 3], Requests.Cancellation);
        data.Time.Advance(TimeSpan.FromHours(20));
        await imports.SaveFileAsync(File(user, "b2", data.Time.GetUtcNow()), [4, 5, 6], Requests.Cancellation);

        data.Time.Advance(TimeSpan.FromHours(5));
        await data.Get<IHousekeeping>().RemoveExpiredAsync(Requests.Cancellation);

        Assert.Null(await imports.FindFileAsync(user.HouseholdId, Sha("a1"), Requests.Cancellation));
        Assert.False(System.IO.File.Exists(Path.Combine(blobFolder, "a1", Sha("a1"))));
        Assert.NotNull(await imports.FindFileAsync(user.HouseholdId, Sha("b2"), Requests.Cancellation));
        Assert.True(System.IO.File.Exists(Path.Combine(blobFolder, "b2", Sha("b2"))));
    }

    private static EvidenceFile File(User user, string prefix, DateTimeOffset uploadedAt) =>
        new(user.HouseholdId, Sha(prefix), $"{prefix}.csv", TableFormat.Csv, 3, user.Id, uploadedAt);

    private static string Sha(string prefix) => prefix + new string('0', 62);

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
