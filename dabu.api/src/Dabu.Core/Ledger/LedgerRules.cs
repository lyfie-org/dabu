using Dabu.Core.Money;

namespace Dabu.Core.Ledger;

public static class LedgerRules
{
    public const int MaxLines = 100;

    public static PostingPlan Plan(
        IReadOnlyList<EntryLine> lines,
        IReadOnlyDictionary<Guid, Account> openAccounts,
        IReadOnlySet<Guid> categories,
        Func<Guid> newId)
    {
        if (lines.Count is 0 or > MaxLines)
        {
            return PostingPlan.Rejected($"An entry needs between 1 and {MaxLines} lines.");
        }

        var accountIds = lines.Where(line => line.AccountId is not null).Select(line => line.AccountId!.Value).ToList();
        if (accountIds.Count == 0)
        {
            return PostingPlan.Rejected("An entry needs at least one line on an account.");
        }

        if (accountIds.Distinct().Count() != accountIds.Count)
        {
            return PostingPlan.Rejected("Each account can appear on only one line of an entry.");
        }

        if (accountIds.Any(id => !openAccounts.ContainsKey(id)))
        {
            return PostingPlan.Rejected("One of the accounts does not exist, is closed, or is not yours.");
        }

        var accountCurrencies = accountIds.Select(id => openAccounts[id].Currency).Distinct().ToList();
        var postings = new List<Posting>(lines.Count + 2);
        foreach (var line in lines)
        {
            var posting = ToPosting(line, openAccounts, categories, accountCurrencies, newId, out var error);
            if (posting is null)
            {
                return PostingPlan.Rejected(error!);
            }

            postings.Add(posting);
        }

        return Balance(postings, newId);
    }

    public static IReadOnlyList<Posting> Opening(Account account, long minorUnits, Func<Guid> newId) =>
    [
        new(newId(), PostingKind.Account, account.Id, null, minorUnits, account.Currency),
        new(newId(), PostingKind.Opening, null, null, -minorUnits, account.Currency),
    ];

    public static bool IsBalanced(IEnumerable<Posting> postings) =>
        postings.GroupBy(posting => posting.Currency).All(group => group.Sum(posting => posting.MinorUnits) == 0);

    private static Posting? ToPosting(
        EntryLine line,
        IReadOnlyDictionary<Guid, Account> openAccounts,
        IReadOnlySet<Guid> categories,
        List<string> accountCurrencies,
        Func<Guid> newId,
        out string? error)
    {
        error = null;
        if (line.AccountId is not null && line.CategoryId is not null)
        {
            error = "A line goes to an account or to a category, not both.";
            return null;
        }

        if (line.CategoryId is { } categoryId && !categories.Contains(categoryId))
        {
            error = "One of the categories does not exist.";
            return null;
        }

        var account = line.AccountId is { } accountId ? openAccounts[accountId] : null;
        if (account is not null && line.Currency is not null && line.Currency != account.Currency)
        {
            error = $"{account.Name} holds {account.Currency}, so its line cannot be in {line.Currency}.";
            return null;
        }

        var code = account?.Currency ?? line.Currency ?? (accountCurrencies.Count == 1 ? accountCurrencies[0] : null);
        if (code is null)
        {
            error = "Give a currency for each category line when an entry uses several currencies.";
            return null;
        }

        if (!Currencies.TryFind(code, out var currency))
        {
            error = $"{code} is not a currency Dabu knows.";
            return null;
        }

        if (!MinorUnits.TryParse(line.Amount, currency, out var minorUnits))
        {
            error = $"{line.Amount} is not a valid {code} amount.";
            return null;
        }

        if (minorUnits == 0)
        {
            error = "Amounts cannot be zero.";
            return null;
        }

        var kind = account is not null ? PostingKind.Account : line.CategoryId is not null ? PostingKind.Category : PostingKind.Uncategorized;
        return new Posting(newId(), kind, line.AccountId, line.CategoryId, minorUnits, code);
    }

    private static PostingPlan Balance(List<Posting> postings, Func<Guid> newId)
    {
        Dictionary<string, long> sums;
        try
        {
            sums = postings
                .GroupBy(posting => posting.Currency)
                .ToDictionary(group => group.Key, group => group.Aggregate(0L, (sum, posting) => checked(sum + posting.MinorUnits)));
        }
        catch (OverflowException)
        {
            return PostingPlan.Rejected("The amounts are too large.");
        }

        var unbalanced = sums.Where(sum => sum.Value != 0).ToList();
        if (unbalanced.Count == 0)
        {
            return new PostingPlan(postings, null);
        }

        if (sums.Count == 1)
        {
            return PostingPlan.Rejected("The lines must add up to zero.");
        }

        if (!unbalanced.Any(sum => sum.Value < 0) || !unbalanced.Any(sum => sum.Value > 0))
        {
            return PostingPlan.Rejected("A currency exchange needs money leaving in one currency and arriving in another.");
        }

        postings.AddRange(unbalanced.Select(sum => new Posting(newId(), PostingKind.Exchange, null, null, -sum.Value, sum.Key)));
        return new PostingPlan(postings, null);
    }
}
