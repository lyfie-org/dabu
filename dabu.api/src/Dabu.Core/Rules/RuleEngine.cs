using System.Text.RegularExpressions;

namespace Dabu.Core.Rules;

public sealed class RuleEngine
{
    private readonly List<(Rule Rule, Regex? Pattern)> rules;

    public RuleEngine(IEnumerable<Rule> rules)
    {
        this.rules = rules
            .OrderBy(rule => rule.Stage)
            .ThenBy(rule => rule.Position)
            .Select(rule => (rule, rule.When.Pattern()))
            .ToList();
    }

    public RuleOutcome Apply(RuleSubject subject)
    {
        var payee = subject.Payee ?? "";
        Guid? categoryId = null;
        var tags = new List<string>();
        var applied = new List<Rule>();
        foreach (var (rule, pattern) in rules)
        {
            if (!rule.When.Match(payee, subject, pattern))
            {
                continue;
            }

            applied.Add(rule);
            payee = rule.Then.SetPayee ?? payee;
            categoryId = rule.Then.SetCategoryId ?? categoryId;
            tags.AddRange((rule.Then.AddTags ?? []).Where(tag => !tags.Contains(tag, StringComparer.OrdinalIgnoreCase)));
        }

        return new RuleOutcome(applied.Count == 0 ? null : payee, categoryId, tags, applied);
    }
}
