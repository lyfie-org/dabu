using System.Reflection;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace Dabu.Data.Migrations;

public sealed class Migrator(SqliteDatabase database, DataDirectory directory, TimeProvider time, ILogger<Migrator> logger)
{
    private const string ResourcePrefix = "Dabu.Migrations.";

    public static IReadOnlyList<Migration> Embedded { get; } = LoadEmbedded();

    public void Apply(IReadOnlyList<Migration> migrations)
    {
        using var connection = database.Open();
        connection.Execute("pragma journal_mode = wal");
        connection.Execute("""
            create table if not exists schema_migration (
                version integer primary key,
                name text not null,
                applied_at integer not null
            ) strict
            """);

        var applied = connection.Query<int>("select version from schema_migration").ToHashSet();
        var newestKnown = migrations.Count == 0 ? 0 : migrations.Max(migration => migration.Version);
        if (applied.Count > 0 && applied.Max() > newestKnown)
        {
            throw new DatabaseTooNewException(applied.Max(), newestKnown);
        }

        var pending = migrations.Where(migration => !applied.Contains(migration.Version)).OrderBy(migration => migration.Version).ToList();
        if (pending.Count == 0)
        {
            return;
        }

        var snapshot = applied.Count > 0 ? TakeSnapshot(connection, pending[0].Version) : null;
        connection.Execute("pragma foreign_keys = off");
        try
        {
            ApplyInTransaction(connection, pending, snapshot);
        }
        finally
        {
            connection.Execute("pragma foreign_keys = on");
        }

        logger.LogInformation("Database is at version {Version}", pending[^1].Version);
    }

    private void ApplyInTransaction(SqliteConnection connection, List<Migration> pending, string? snapshot)
    {
        using var transaction = connection.BeginTransaction();
        foreach (var migration in pending)
        {
            try
            {
                connection.Execute(migration.Sql, transaction: transaction);
                connection.Execute(
                    "insert into schema_migration (version, name, applied_at) values (@Version, @Name, @AppliedAt)",
                    new { migration.Version, migration.Name, AppliedAt = time.GetUtcNow() },
                    transaction);
            }
            catch (SqliteException exception)
            {
                throw new MigrationFailedException(migration, snapshot, exception);
            }
        }

        var brokenLinks = connection.Query("pragma foreign_key_check", transaction: transaction).Count();
        if (brokenLinks > 0)
        {
            throw new MigrationFailedException(
                pending[^1],
                snapshot,
                new InvalidDataException($"{brokenLinks} rows would point at rows that no longer exist."));
        }

        transaction.Commit();
    }

    private string TakeSnapshot(SqliteConnection connection, int nextVersion)
    {
        Directory.CreateDirectory(directory.SnapshotFolder);
        var file = Path.Combine(directory.SnapshotFolder, $"dabu-before-v{nextVersion}-{time.GetUtcNow():yyyyMMddHHmmss}.db");
        connection.Execute("vacuum into @file", new { file });
        logger.LogInformation("Saved a copy of the database to {Snapshot} before upgrading", file);
        return file;
    }

    private static List<Migration> LoadEmbedded()
    {
        var assembly = typeof(Migrator).Assembly;
        return assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            .Select(name => Parse(name[ResourcePrefix.Length..^".sql".Length], Read(assembly, name)))
            .OrderBy(migration => migration.Version)
            .ToList();
    }

    private static Migration Parse(string fileName, string sql)
    {
        var separator = fileName.IndexOf('_');
        return new Migration(int.Parse(fileName[..separator]), fileName[(separator + 1)..], sql);
    }

    private static string Read(Assembly assembly, string resourceName)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
