namespace Dabu.Data.Migrations;

public sealed class DatabaseTooNewException(int databaseVersion, int newestKnownVersion)
    : Exception(
        $"This database was upgraded by a newer version of Dabu (schema {databaseVersion}), and this version only knows schema {newestKnownVersion}. " +
        "Start the newer version again, or restore the copy in the snapshots folder that was saved before that upgrade.");
