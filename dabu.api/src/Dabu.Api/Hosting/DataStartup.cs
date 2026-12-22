using Dabu.Core.Ledger;
using Dabu.Data;
using Dabu.Data.Migrations;
using Dabu.Data.Storage;

namespace Dabu.Api.Hosting;

public static class DataStartup
{
    public static DataDirectory ResolveDataDirectory(IServiceProvider services)
    {
        var configuration = services.GetRequiredService<IConfiguration>();
        var environment = services.GetRequiredService<IHostEnvironment>();
        var root = configuration["DATA_DIR"] ?? Path.Combine(environment.ContentRootPath, "data");
        return new DataDirectory(Path.GetFullPath(root));
    }

    public static async Task PrepareDataAsync(this WebApplication app)
    {
        var directory = app.Services.GetRequiredService<DataDirectory>();
        Directory.CreateDirectory(directory.Root);

        var fileSystem = FileSystemProbe.TypeOf(directory.Root);
        if (FileSystemProbe.IsNetwork(fileSystem) && !app.Configuration.GetValue<bool>("ALLOW_NETWORK_FS"))
        {
            throw new StartupRefusedException(
                $"The data folder {directory.Root} is on a network filesystem ({fileSystem}), where SQLite can corrupt data. " +
                "Use a local disk or a Docker volume, or set DABU_ALLOW_NETWORK_FS=true to accept the risk.");
        }

        try
        {
            app.Services.GetRequiredService<Migrator>().Apply(Migrator.Embedded);
        }
        catch (MigrationFailedException exception)
        {
            throw new StartupRefusedException(exception.Message);
        }
        catch (DatabaseTooNewException exception)
        {
            throw new StartupRefusedException(exception.Message);
        }

        var indexed = await app.Services.GetRequiredService<IEntryStore>().IndexUnsearchableAsync(CancellationToken.None);
        if (indexed > 0)
        {
            app.Logger.LogInformation("Added {Count} entries to the search index", indexed);
        }
    }
}
