namespace Dabu.Core.Rules;

public sealed record RuleActions(string? SetPayee = null, Guid? SetCategoryId = null, IReadOnlyList<string>? AddTags = null)
{
    public bool IsEmpty => SetPayee is null && SetCategoryId is null && (AddTags is null || AddTags.Count == 0);
}
