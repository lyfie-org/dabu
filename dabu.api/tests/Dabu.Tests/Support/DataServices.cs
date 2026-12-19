using Dabu.Data;
using Dabu.Data.Migrations;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Dabu.Tests.Support;

public sealed class DataServices : IDisposable
{
    private readonly ServiceProvider provider;
    private readonly DataDirectory directory = new(ScratchFolder.Create());

    public DataServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(Time);
        services.AddDabuData(_ => directory);
        provider = services.BuildServiceProvider();
        Get<Migrator>().Apply(Migrator.Embedded);
    }

    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 18, 9, 0, 0, TimeSpan.Zero));

    public T Get<T>() where T : notnull => provider.GetRequiredService<T>();

    public void Dispose()
    {
        provider.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(directory.Root, recursive: true);
    }
}
