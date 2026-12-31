using Dabu.Core.Money;

namespace Dabu.Core.Budgets;

public sealed record AmountChange(long Before, long Now);

public sealed record CategoryChange(Guid CategoryId, AmountChange Spent);

public sealed record SpendingChanges(
    AmountChange MoneyIn,
    AmountChange MoneyOut,
    IReadOnlyList<CategoryChange> Categories,
    IReadOnlyList<string> MissingRates)
{
    private const int CategoriesShown = 3;

    public static SpendingChanges Compare(
        IReadOnlyList<SpendingTotal> before,
        IReadOnlyList<SpendingTotal> now,
        RateBook rates,
        string currency,
        DateOnly on)
    {
        var missing = before.Concat(now)
            .Select(total => total.Currency)
            .Distinct()
            .Where(code => code != currency && rates.Find(code, currency, on) is null)
            .Order(StringComparer.Ordinal)
            .ToList();

        var earlier = Converted(before);
        var current = Converted(now);
        var spentBefore = ByCategory(earlier);
        var spentNow = ByCategory(current);
        var categories = spentBefore.Keys.Union(spentNow.Keys)
            .Select(id => new CategoryChange(
                id,
                new AmountChange(Math.Max(0, spentBefore.GetValueOrDefault(id)), Math.Max(0, spentNow.GetValueOrDefault(id)))))
            .Where(change => change.Spent.Now != change.Spent.Before)
            .OrderByDescending(change => Math.Abs(change.Spent.Now - change.Spent.Before))
            .Take(CategoriesShown)
            .ToList();

        return new SpendingChanges(
            new AmountChange(Received(earlier), Received(current)),
            new AmountChange(Spent(earlier), Spent(current)),
            categories,
            missing);

        List<(Guid? CategoryId, long MinorUnits)> Converted(IEnumerable<SpendingTotal> totals) =>
            totals
                .Where(total => total.CategoryId is not null)
                .GroupBy(total => total.CategoryId)
                .Select(category => (category.Key, category.Sum(InCurrency)))
                .Concat(totals.Where(total => total.CategoryId is null).Select(total => (total.CategoryId, InCurrency(total))))
                .ToList();

        long InCurrency(SpendingTotal total) => rates.Convert(total.MinorUnits, total.Currency, currency, on)?.MinorUnits ?? 0;
    }

    private static Dictionary<Guid, long> ByCategory(IEnumerable<(Guid? CategoryId, long MinorUnits)> totals) =>
        totals.Where(total => total.CategoryId is not null).ToDictionary(total => total.CategoryId!.Value, total => total.MinorUnits);

    private static long Received(IEnumerable<(Guid? CategoryId, long MinorUnits)> totals) =>
        -totals.Where(total => total.MinorUnits < 0).Sum(total => total.MinorUnits);

    private static long Spent(IEnumerable<(Guid? CategoryId, long MinorUnits)> totals) =>
        totals.Where(total => total.MinorUnits > 0).Sum(total => total.MinorUnits);
}
