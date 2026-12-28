using System.Text.Json;
using System.Text.Json.Serialization;
using Dabu.Core.Audit;
using Dabu.Core.Rules;
using Dabu.Data.Audit;
using Dapper;

namespace Dabu.Data.Rules;

internal sealed class SqliteRuleStore(SqliteDatabase database, SqliteWriter writer, TimeProvider time) : IRuleStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public async Task<IReadOnlyList<Rule>> ListAsync(Guid householdId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var rules = await connection.QueryAsync<RuleRecord>(new CommandDefinition(
            """
            select id, household_id, stage, position, name, conditions, actions, updated_at
            from rule where household_id = @householdId order by stage, position
            """,
            new { householdId },
            cancellationToken: cancellationToken));
        return rules.Select(rule => rule.ToRule()).OrderBy(rule => rule.Stage).ThenBy(rule => rule.Position).ToList();
    }

    public Task SaveAsync(Rule rule, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var position = await connection.ExecuteScalarAsync<long>(
                """
                select coalesce(
                    (select position from rule where id = @Id and household_id = @HouseholdId and stage = @Stage),
                    (select max(position) + 1 from rule where household_id = @HouseholdId and stage = @Stage),
                    0)
                """,
                new { rule.Id, rule.HouseholdId, Stage = StageColumn(rule.Stage) },
                transaction);
            await connection.ExecuteAsync(
                """
                insert into rule (id, household_id, stage, position, name, conditions, actions, updated_at)
                values (@Id, @HouseholdId, @Stage, @Position, @Name, @Conditions, @Actions, @UpdatedAt)
                on conflict (id) do update set
                    stage = excluded.stage,
                    position = excluded.position,
                    name = excluded.name,
                    conditions = excluded.conditions,
                    actions = excluded.actions,
                    updated_at = excluded.updated_at
                where rule.household_id = excluded.household_id
                """,
                new
                {
                    rule.Id,
                    rule.HouseholdId,
                    Stage = StageColumn(rule.Stage),
                    Position = position,
                    rule.Name,
                    Conditions = JsonSerializer.Serialize(rule.When, Json),
                    Actions = JsonSerializer.Serialize(rule.Then, Json),
                    rule.UpdatedAt,
                },
                transaction);
            await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "rule.saved", rule.Id.ToString());
        }, cancellationToken);

    public Task<bool> RemoveAsync(Guid householdId, Guid id, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var removed = await connection.ExecuteAsync("delete from rule where household_id = @householdId and id = @id", new { householdId, id }, transaction) == 1;
            if (removed)
            {
                await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "rule.removed", id.ToString());
            }

            return removed;
        }, cancellationToken);

    public Task ReorderAsync(Guid householdId, RuleStage stage, IReadOnlyList<Guid> order, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            for (var position = 0; position < order.Count; position++)
            {
                await connection.ExecuteAsync(
                    "update rule set position = @position where household_id = @householdId and stage = @stage and id = @id",
                    new { position, householdId, stage = StageColumn(stage), id = order[position] },
                    transaction);
            }

            await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "rule.reordered", StageColumn(stage));
        }, cancellationToken);

    public Task LearnAsync(Guid householdId, string key, string? payee, Guid? categoryId, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            (connection, transaction) => connection.ExecuteAsync(
                """
                insert into learned_choice (household_id, key, payee, category_id, uses, last_used_at)
                values (@householdId, @key, @payee, @categoryId, 1, @now)
                on conflict (household_id, key) do update set
                    uses = case when learned_choice.payee is excluded.payee and learned_choice.category_id is excluded.category_id
                        then learned_choice.uses + 1 else 1 end,
                    payee = excluded.payee,
                    category_id = excluded.category_id,
                    last_used_at = excluded.last_used_at
                """,
                new { householdId, key, payee, categoryId, now = time.GetUtcNow() },
                transaction),
            cancellationToken);

    public async Task<IReadOnlyDictionary<string, LearnedChoice>> LearnedAsync(
        Guid householdId,
        IReadOnlyCollection<string> keys,
        CancellationToken cancellationToken)
    {
        if (keys.Count == 0)
        {
            return new Dictionary<string, LearnedChoice>();
        }

        await using var connection = await database.OpenAsync(cancellationToken);
        var choices = await connection.QueryAsync<LearnedRecord>(new CommandDefinition(
            "select key, payee, category_id, uses from learned_choice where household_id = @householdId and key in @keys",
            new { householdId, keys },
            cancellationToken: cancellationToken));
        return choices.ToDictionary(choice => choice.Key, choice => new LearnedChoice(choice.Key, choice.Payee, choice.CategoryId, (int)choice.Uses));
    }

    private static string StageColumn(RuleStage stage) => stage.ToString().ToLowerInvariant();

    private sealed record LearnedRecord(string Key, string? Payee, Guid? CategoryId, long Uses);

    private sealed record RuleRecord(Guid Id, Guid HouseholdId, string Stage, long Position, string Name, string Conditions, string Actions, DateTimeOffset UpdatedAt)
    {
        public Rule ToRule() =>
            new(
                Id,
                HouseholdId,
                Enum.Parse<RuleStage>(Stage, ignoreCase: true),
                (int)Position,
                Name,
                JsonSerializer.Deserialize<RuleConditions>(Conditions, Json)!,
                JsonSerializer.Deserialize<RuleActions>(Actions, Json)!,
                UpdatedAt);
    }
}
