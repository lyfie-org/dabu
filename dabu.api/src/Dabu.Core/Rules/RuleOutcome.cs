namespace Dabu.Core.Rules;

public sealed record RuleOutcome(string? Payee, Guid? CategoryId, IReadOnlyList<string> Tags, IReadOnlyList<Rule> Applied);
