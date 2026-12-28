namespace Dabu.Core.Rules;

public sealed record LearnedChoice(string Key, string? Payee, Guid? CategoryId, int Uses);
