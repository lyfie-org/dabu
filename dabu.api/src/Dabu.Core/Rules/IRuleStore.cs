using Dabu.Core.Audit;

namespace Dabu.Core.Rules;

public interface IRuleStore
{
    Task<IReadOnlyList<Rule>> ListAsync(Guid householdId, CancellationToken cancellationToken);

    Task SaveAsync(Rule rule, Actor actor, CancellationToken cancellationToken);

    Task<bool> RemoveAsync(Guid householdId, Guid id, Actor actor, CancellationToken cancellationToken);

    Task ReorderAsync(Guid householdId, RuleStage stage, IReadOnlyList<Guid> order, Actor actor, CancellationToken cancellationToken);

    Task LearnAsync(Guid householdId, string key, string? payee, Guid? categoryId, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<string, LearnedChoice>> LearnedAsync(Guid householdId, IReadOnlyCollection<string> keys, CancellationToken cancellationToken);
}
