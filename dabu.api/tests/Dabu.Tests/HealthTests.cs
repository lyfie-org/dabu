using System.Net;
using System.Net.Http.Json;
using Dabu.Tests.Support;

namespace Dabu.Tests;

public sealed class HealthTests : IAsyncDisposable
{
    private readonly DabuFactory factory = new();

    [Fact]
    public async Task HealthReportsVersionDatabaseAndWritableDataFolder()
    {
        var response = await factory.CreateClient().GetAsync("/health", TestContext.Current.CancellationToken);
        var report = await response.Content.ReadFromJsonAsync<HealthReport>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("ok", report!.Status);
        Assert.Equal("ok", report.Database);
        Assert.True(report.DataDirectoryWritable);
        Assert.Matches(@"^\d+\.\d+\.\d+", report.Version);
    }

    public ValueTask DisposeAsync() => factory.DisposeAsync();

    private sealed record HealthReport(string Status, string Version, string Database, bool DataDirectoryWritable, string FileSystem);
}
