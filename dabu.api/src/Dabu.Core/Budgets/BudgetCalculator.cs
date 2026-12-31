using Dabu.Core.Ledger;
using Dabu.Core.Money;

namespace Dabu.Core.Budgets;

public sealed record BudgetStatus(Budget Budget, long Limit, long Carried, long Spent)
{
    public long Available => Limit + Carried;

    public long Left => Available - Spent;
}

public sealed record BudgetReport(
    IReadOnlyList<BudgetStatus> Budgets,
    string Currency,
    long Available,
    long Spent,
    IReadOnlyList<string> MissingRates);

public static class BudgetCalculator
{
    public static MonthPeriod FirstPeriodNeeded(IEnumerable<Budget> budgets, MonthPeriod first)
    {
        var earliest = budgets.Min(budget => budget.RolloverFrom) ?? first.Key;
        return earliest < first.Key ? MonthPeriod.FromKey(earliest, first.StartDay) : first;
    }

    public static BudgetReport Calculate(
        IReadOnlyList<Budget> budgets,
        IReadOnlyList<Category> categories,
        IReadOnlyList<SpendingTotal> spending,
        IReadOnlyDictionary<int, RateBook> ratesByMonth,
        IReadOnlyList<MonthPeriod> periods,
        string currency)
    {
        var missing = new SortedSet<string>(StringComparer.Ordinal);
        var parents = categories.ToDictionary(category => category.Id, category => category.ParentId);
        var statuses = budgets.Select(budget => Status(budget, parents, spending, ratesByMonth, periods, missing)).ToList();

        var budgeted = budgets.Select(budget => budget.CategoryId).ToHashSet();
        long available = 0;
        long spent = 0;
        foreach (var status in statuses.Where(status => !HasBudgetAbove(status.Budget.CategoryId, parents, budgeted)))
        {
            var month = periods[^1];
            var limitInCurrency = Convert(status.Available, status.Budget.Currency, currency, month, ratesByMonth, missing);
            var spentInCurrency = Convert(status.Spent, status.Budget.Currency, currency, month, ratesByMonth, missing);
            available = checked(available + limitInCurrency);
            spent = checked(spent + spentInCurrency);
        }

        return new BudgetReport(statuses, currency, available, spent, missing.ToList());
    }

    private static BudgetStatus Status(
        Budget budget,
        IReadOnlyDictionary<Guid, Guid?> parents,
        IReadOnlyList<SpendingTotal> spending,
        IReadOnlyDictionary<int, RateBook> ratesByMonth,
        IReadOnlyList<MonthPeriod> periods,
        SortedSet<string> missing)
    {
        var startDay = periods[0].StartDay;
        var spentByMonth = spending
            .Where(total => IsWithin(total.CategoryId!.Value, budget.CategoryId, parents))
            .GroupBy(total => total.Month)
            .ToDictionary(
                month => month.Key,
                month => month.Sum(total =>
                    Convert(total.MinorUnits, total.Currency, budget.Currency, MonthPeriod.FromKey(total.Month, startDay), ratesByMonth, missing)));

        long carried = 0;
        if (budget.RolloverFrom is { } rolloverFrom)
        {
            for (var period = MonthPeriod.FromKey(rolloverFrom, startDay); period.Key < periods[0].Key; period = period.Add(1))
            {
                carried = checked(carried + budget.LimitIn(period.Key) - spentByMonth.GetValueOrDefault(period.Key));
            }
        }

        return new BudgetStatus(
            budget,
            periods.Sum(period => budget.LimitIn(period.Key)),
            carried,
            periods.Sum(period => spentByMonth.GetValueOrDefault(period.Key)));
    }

    private static long Convert(
        long minorUnits,
        string from,
        string to,
        MonthPeriod period,
        IReadOnlyDictionary<int, RateBook> ratesByMonth,
        SortedSet<string> missing)
    {
        if (from == to)
        {
            return minorUnits;
        }

        if (ratesByMonth[period.Key].Convert(minorUnits, from, to, period.End) is { } conversion)
        {
            return conversion.MinorUnits;
        }

        missing.Add(from);
        return 0;
    }

    private static bool HasBudgetAbove(Guid categoryId, IReadOnlyDictionary<Guid, Guid?> parents, HashSet<Guid> budgeted) =>
        parents[categoryId] is { } parentId && (budgeted.Contains(parentId) || HasBudgetAbove(parentId, parents, budgeted));

    private static bool IsWithin(Guid categoryId, Guid ancestorId, IReadOnlyDictionary<Guid, Guid?> parents) =>
        categoryId == ancestorId || (parents[categoryId] is { } parentId && IsWithin(parentId, ancestorId, parents));
}
