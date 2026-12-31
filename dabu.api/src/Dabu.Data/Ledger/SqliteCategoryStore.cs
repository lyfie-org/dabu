using Dabu.Core.Audit;
using Dabu.Core.Ledger;
using Dabu.Data.Audit;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Dabu.Data.Ledger;

internal sealed class SqliteCategoryStore(SqliteDatabase database, SqliteWriter writer, TimeProvider time) : ICategoryStore
{
    public async Task<IReadOnlyList<Category>> ListAsync(Guid householdId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var categories = await connection.QueryAsync<Category>(new CommandDefinition(
            "select id, household_id, parent_id, name, created_at from category where household_id = @householdId order by name collate nocase",
            new { householdId },
            cancellationToken: cancellationToken));
        return categories.AsList();
    }

    public Task<bool> TryCreateAsync(Category category, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            if (await NameTakenAsync(connection, transaction, category.HouseholdId, category.ParentId, category.Name, null))
            {
                return false;
            }

            await connection.ExecuteAsync(
                """
                insert into category (id, household_id, parent_id, name, created_at)
                values (@Id, @HouseholdId, @ParentId, @Name, @CreatedAt)
                """,
                category,
                transaction);
            await AuditTrail.AppendAsync(connection, transaction, category.CreatedAt, actor, "category.created", category.Name);
            return true;
        }, cancellationToken);

    public Task<bool> TryUpdateAsync(Guid householdId, Guid id, string name, Guid? parentId, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            if (await NameTakenAsync(connection, transaction, householdId, parentId, name, id))
            {
                return false;
            }

            var updated = await connection.ExecuteAsync(
                "update category set name = @name, parent_id = @parentId where household_id = @householdId and id = @id",
                new { householdId, id, name, parentId },
                transaction) == 1;
            if (updated)
            {
                await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "category.updated", name);
            }

            return updated;
        }, cancellationToken);

    public Task<CategoryRemoval> RemoveAsync(Guid householdId, Guid id, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var inUse = await connection.ExecuteScalarAsync<bool>(
                """
                select exists (select 1 from posting where category_id = @id)
                    or exists (select 1 from category where parent_id = @id)
                """,
                new { id },
                transaction);
            if (inUse)
            {
                return CategoryRemoval.InUse;
            }

            await connection.ExecuteAsync(
                """
                delete from budget_limit where budget_id in (
                    select budget.id from budget join category on category.id = budget.category_id
                    where category.household_id = @householdId and category.id = @id);
                delete from budget where category_id in (select id from category where household_id = @householdId and id = @id);
                """,
                new { householdId, id },
                transaction);

            var removed = await connection.ExecuteAsync(
                "delete from category where household_id = @householdId and id = @id",
                new { householdId, id },
                transaction) == 1;
            if (!removed)
            {
                return CategoryRemoval.NotFound;
            }

            await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "category.removed", id.ToString());
            return CategoryRemoval.Removed;
        }, cancellationToken);

    private static Task<bool> NameTakenAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Guid householdId,
        Guid? parentId,
        string name,
        Guid? exceptId) =>
        connection.ExecuteScalarAsync<bool>(
            """
            select exists (
                select 1 from category
                where household_id = @householdId
                    and parent_id is @parentId
                    and name = @name collate nocase
                    and (@exceptId is null or id <> @exceptId))
            """,
            new { householdId, parentId, name, exceptId },
            transaction);
}
