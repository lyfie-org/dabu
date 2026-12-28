using Dabu.Core.Rules;

namespace Dabu.Api.Rules;

public sealed record RuleView(Guid Id, RuleStage Stage, int Position, string Name, RuleConditions When, RuleActions Then)
{
    public static RuleView From(Rule rule) => new(rule.Id, rule.Stage, rule.Position, rule.Name, rule.When, rule.Then);
}

public sealed record RulePreview(int Matching, int Checked, IReadOnlyList<string> Examples);
