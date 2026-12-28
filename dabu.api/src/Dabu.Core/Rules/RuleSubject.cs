namespace Dabu.Core.Rules;

public sealed record RuleSubject(string? Payee, Guid AccountId, decimal Amount);
