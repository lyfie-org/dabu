using Dabu.Core.Audit;
using Dabu.Core.Imports;
using Dabu.Data.Audit;
using Dapper;

namespace Dabu.Data.Imports;

internal sealed class SqliteImportProfileStore(SqliteDatabase database, SqliteWriter writer, TimeProvider time) : IImportProfileStore
{
    public async Task<IReadOnlyList<ImportProfile>> ListAsync(Guid householdId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var profiles = await connection.QueryAsync<ProfileRecord>(new CommandDefinition(
            "select id, household_id, name, mapping, updated_at from import_profile where household_id = @householdId order by name collate nocase",
            new { householdId },
            cancellationToken: cancellationToken));
        return profiles.Select(profile => profile.ToProfile()).ToList();
    }

    public Task<bool> SaveAsync(ImportProfile profile, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var nameTaken = await connection.ExecuteScalarAsync<long>(
                "select count(*) from import_profile where household_id = @HouseholdId and name = @Name collate nocase and id <> @Id",
                new { profile.HouseholdId, profile.Name, profile.Id },
                transaction) > 0;
            if (nameTaken)
            {
                return false;
            }

            var saved = await connection.ExecuteAsync(
                """
                insert into import_profile (id, household_id, name, mapping, updated_at)
                values (@Id, @HouseholdId, @Name, @Mapping, @UpdatedAt)
                on conflict (id) do update set name = excluded.name, mapping = excluded.mapping, updated_at = excluded.updated_at
                where import_profile.household_id = excluded.household_id
                """,
                new { profile.Id, profile.HouseholdId, profile.Name, Mapping = ImportRows.ToJson(profile.Mapping), profile.UpdatedAt },
                transaction) == 1;
            if (saved)
            {
                await AuditTrail.AppendAsync(connection, transaction, profile.UpdatedAt, actor, "import-profile.saved", profile.Id.ToString());
            }

            return saved;
        }, cancellationToken);

    public Task<bool> RemoveAsync(Guid householdId, Guid id, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var removed = await connection.ExecuteAsync(
                "delete from import_profile where household_id = @householdId and id = @id",
                new { householdId, id },
                transaction) == 1;
            if (removed)
            {
                await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "import-profile.removed", id.ToString());
            }

            return removed;
        }, cancellationToken);

    private sealed record ProfileRecord(Guid Id, Guid HouseholdId, string Name, string Mapping, DateTimeOffset UpdatedAt)
    {
        public ImportProfile ToProfile() => new(Id, HouseholdId, Name, ImportRows.FromJson<ColumnMapping>(Mapping), UpdatedAt);
    }
}
