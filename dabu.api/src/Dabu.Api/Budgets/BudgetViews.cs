using Dabu.Api.Ledger;
using Dabu.Core.Budgets;

namespace Dabu.Api.Budgets;

public sealed record BudgetView(
    Guid Id,
    Guid CategoryId,
    AmountView MonthlyLimit,
    bool Rollover,
    AmountView Limit,
    AmountView Carried,
    AmountView Available,
    AmountView Spent,
    AmountView Left)
{
    public static BudgetView From(BudgetStatus status, MonthPeriod current)
    {
        return new BudgetView(
            status.Budget.Id,
            status.Budget.CategoryId,
            Amount(status.Budget.LimitIn(current.Key)),
            status.Budget.RolloverFrom is not null,
            Amount(status.Limit),
            Amount(status.Carried),
            Amount(status.Available),
            Amount(status.Spent),
            Amount(status.Left));

        AmountView Amount(long minorUnits) => AmountView.From(minorUnits, status.Budget.Currency);
    }
}

public sealed record BudgetPage(
    string Month,
    DateOnly From,
    DateOnly To,
    AmountView Available,
    AmountView Spent,
    AmountView Left,
    IReadOnlyList<BudgetView> Budgets,
    IReadOnlyList<string> MissingRates);

public sealed record AmountChangeView(AmountView Before, AmountView Now)
{
    public static AmountChangeView From(AmountChange change, string currency) =>
        new(AmountView.From(change.Before, currency), AmountView.From(change.Now, currency));
}

public sealed record CategoryChangeView(Guid CategoryId, AmountChangeView Spent);

public sealed record ChangesView(
    DateOnly From,
    DateOnly To,
    DateOnly BeforeFrom,
    DateOnly BeforeTo,
    AmountChangeView MoneyIn,
    AmountChangeView MoneyOut,
    IReadOnlyList<CategoryChangeView> Categories,
    IReadOnlyList<string> MissingRates);
