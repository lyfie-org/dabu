namespace Dabu.Data.Migrations;

public sealed class MigrationFailedException(Migration migration, string? snapshot, Exception inner)
    : Exception(Describe(migration, snapshot, inner), inner)
{
    public string? Snapshot { get; } = snapshot;

    private static string Describe(Migration migration, string? snapshot, Exception inner)
    {
        var failure = $"Database migration {migration.Version} ({migration.Name}) failed: {inner.Message} Nothing was changed.";
        return snapshot is null ? failure : $"{failure} A copy from before the upgrade is at {snapshot}.";
    }
}
