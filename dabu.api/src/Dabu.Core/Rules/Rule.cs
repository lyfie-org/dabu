namespace Dabu.Core.Rules;

public sealed record Rule(
    Guid Id,
    Guid HouseholdId,
    RuleStage Stage,
    int Position,
    string Name,
    RuleConditions When,
    RuleActions Then,
    DateTimeOffset UpdatedAt)
{
    public string? Problem()
    {
        if (When.IsEmpty)
        {
            return "Give the rule at least one condition.";
        }

        if (Then.IsEmpty)
        {
            return "Give the rule at least one thing to do.";
        }

        if (When.AmountAtLeast < 0 || When.AmountAtMost < 0 || When.AmountAtLeast > When.AmountAtMost)
        {
            return "The amount range does not make sense.";
        }

        try
        {
            When.Pattern();
        }
        catch (ArgumentException exception)
        {
            return $"The payee pattern does not work: {exception.Message}";
        }

        return null;
    }
}
