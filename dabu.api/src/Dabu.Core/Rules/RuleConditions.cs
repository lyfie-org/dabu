using System.Text.RegularExpressions;

namespace Dabu.Core.Rules;

public sealed record RuleConditions(
    string? PayeeContains = null,
    string? PayeeStartsWith = null,
    string? PayeeIs = null,
    string? PayeeMatches = null,
    Guid? AccountId = null,
    MoneyDirection? Direction = null,
    decimal? AmountAtLeast = null,
    decimal? AmountAtMost = null)
{
    public bool IsEmpty =>
        PayeeContains is null && PayeeStartsWith is null && PayeeIs is null && PayeeMatches is null && AccountId is null
        && Direction is null && AmountAtLeast is null && AmountAtMost is null;

    public Regex? Pattern() =>
        PayeeMatches is null ? null : new Regex(PayeeMatches, RegexOptions.NonBacktracking | RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100));

    public bool Match(string payee, RuleSubject subject, Regex? pattern)
    {
        if (PayeeContains is not null && !payee.Contains(PayeeContains, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (PayeeStartsWith is not null && !payee.StartsWith(PayeeStartsWith, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (PayeeIs is not null && !payee.Equals(PayeeIs, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (pattern is not null && !Matches(pattern, payee))
        {
            return false;
        }

        if (AccountId is { } accountId && accountId != subject.AccountId)
        {
            return false;
        }

        if (Direction is { } direction && direction != (subject.Amount < 0 ? MoneyDirection.Out : MoneyDirection.In))
        {
            return false;
        }

        var size = Math.Abs(subject.Amount);
        return (AmountAtLeast is not { } least || size >= least) && (AmountAtMost is not { } most || size <= most);
    }

    private static bool Matches(Regex pattern, string payee)
    {
        try
        {
            return pattern.IsMatch(payee);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }
}
