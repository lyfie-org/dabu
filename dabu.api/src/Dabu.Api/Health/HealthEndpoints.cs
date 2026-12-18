using System.Reflection;
using Dabu.Data;
using Dabu.Data.Storage;

namespace Dabu.Api.Health;

public static class HealthEndpoints
{
    private static readonly string Version = typeof(HealthEndpoints).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    public static void MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/health", Check).AllowAnonymous();
    }

    private static async Task<IResult> Check(SqliteDatabase database, DataDirectory directory, CancellationToken cancellationToken)
    {
        var databaseOk = await database.AnswersAsync(cancellationToken);
        var writable = DataDirectoryIsWritable(directory);
        var report = new HealthReport(
            databaseOk && writable ? "ok" : "failing",
            Version,
            databaseOk ? "ok" : "failing",
            writable,
            FileSystemProbe.TypeOf(directory.Root));

        return Results.Json(report, statusCode: report.Status == "ok" ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
    }

    private static bool DataDirectoryIsWritable(DataDirectory directory)
    {
        var probe = Path.Combine(directory.Root, ".write-check");
        try
        {
            File.WriteAllBytes(probe, []);
            File.Delete(probe);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private sealed record HealthReport(string Status, string Version, string Database, bool DataDirectoryWritable, string FileSystem);
}
