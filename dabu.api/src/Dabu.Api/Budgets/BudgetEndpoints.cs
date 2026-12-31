using System.Globalization;
using Dabu.Api.Accounts;
using Dabu.Api.Ledger;
using Dabu.Api.Rates;
using Dabu.Core.Budgets;
using Dabu.Core.Ledger;
using Dabu.Core.Money;
using Dabu.Core.Settings;
using Dabu.Core.Users;

namespace Dabu.Api.Budgets;

public static class BudgetEndpoints
{
    public static void MapBudgetEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/budgets", ListBudgets);
        app.MapPut("/api/v1/budgets/{id:guid}", SaveBudget);
        app.MapDelete("/api/v1/budgets/{id:guid}", RemoveBudget);
        app.MapGet("/api/v1/changes", ListChanges);
    }

    private static async Task<IResult> ListBudgets(
        string? month,
        bool? year,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ICategoryStore categories,
        ISettingsStore settings,
        IBudgetStore budgets,
        ISpendingStore spending,
        IRateStore rates,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var preferences = await settings.GetAsync(user.Id, cancellationToken);
        var today = Today(time);
        var current = MonthPeriod.Containing(today, preferences.MonthStartDay);
        var chosen = current;
        if (month is not null)
        {
            if (!DateOnly.TryParseExact($"{month}-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var asked)
                || asked.Year is < 1900 or > 2200)
            {
                return Results.Problem("Ask for a month as YYYY-MM.", statusCode: StatusCodes.Status400BadRequest);
            }

            chosen = new MonthPeriod(asked.Year, asked.Month, preferences.MonthStartDay);
        }

        var visible = await accounts.ListVisibleAsync(user.Id, cancellationToken);
        var currency = (await RateEndpoints.ReportCurrencyAsync(null, user, visible, settings, cancellationToken))!;
        var owned = await budgets.ListAsync(user.Id, cancellationToken);
        IReadOnlyList<MonthPeriod> periods = year == true ? chosen.FinancialYear(preferences.FinancialYearStartMonth) : [chosen];
        var known = await categories.ListAsync(user.HouseholdId, cancellationToken);
        var totals = owned.Count == 0
            ? []
            : await spending.ByCategoryAsync(
                new SpendingScope(user.HouseholdId, visible.Select(account => account.Id).ToList()),
                known.Select(category => category.Id).ToList(),
                BudgetCalculator.FirstPeriodNeeded(owned, periods[0]).Start,
                periods[^1].End,
                preferences.MonthStartDay,
                cancellationToken);
        var ratesByMonth = await RatesByMonthAsync(owned, totals, periods[^1], today, rates, cancellationToken);
        var report = BudgetCalculator.Calculate(owned, known, totals, ratesByMonth, periods, currency);

        return Results.Ok(new BudgetPage(
            $"{chosen.Year:D4}-{chosen.Month:D2}",
            periods[0].Start,
            periods[^1].End,
            AmountView.From(report.Available, currency),
            AmountView.From(report.Spent, currency),
            AmountView.From(report.Available - report.Spent, currency),
            report.Budgets.Select(status => BudgetView.From(status, current)).ToList(),
            report.MissingRates));
    }

    private static async Task<IResult> SaveBudget(
        Guid id,
        BudgetRequest request,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ICategoryStore categories,
        ISettingsStore settings,
        IBudgetStore budgets,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        if ((await categories.ListAsync(user.HouseholdId, cancellationToken)).All(category => category.Id != request.CategoryId))
        {
            return Results.Problem("Pick one of your categories.", statusCode: StatusCodes.Status400BadRequest);
        }

        var existing = (await budgets.ListAsync(user.Id, cancellationToken)).FirstOrDefault(budget => budget.Id == id);
        var visible = await accounts.ListVisibleAsync(user.Id, cancellationToken);
        var code = existing?.Currency ?? (await RateEndpoints.ReportCurrencyAsync(null, user, visible, settings, cancellationToken))!;
        if (!MinorUnits.TryParse(request.Limit.Trim(), Currencies.Find(code), out var limit) || limit <= 0)
        {
            return Results.Problem($"{request.Limit} is not a valid {code} limit.", statusCode: StatusCodes.Status400BadRequest);
        }

        var preferences = await settings.GetAsync(user.Id, cancellationToken);
        var current = MonthPeriod.Containing(Today(time), preferences.MonthStartDay).Key;
        var budget = new Budget(
            id,
            user.Id,
            request.CategoryId,
            code,
            request.Rollover ? existing?.RolloverFrom ?? current : null,
            existing?.CreatedAt ?? time.GetUtcNow(),
            [new BudgetLimit(current, limit)]);
        return await budgets.TrySaveAsync(budget, Actors.From(context), cancellationToken)
            ? Results.NoContent()
            : Results.Problem("This category already has a budget.", statusCode: StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> RemoveBudget(
        Guid id,
        HttpContext context,
        IUserStore users,
        IBudgetStore budgets,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        return await budgets.RemoveAsync(user.Id, id, Actors.From(context), cancellationToken) ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> ListChanges(
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ICategoryStore categories,
        ISettingsStore settings,
        ISpendingStore spending,
        IRateStore rates,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var preferences = await settings.GetAsync(user.Id, cancellationToken);
        var visible = await accounts.ListVisibleAsync(user.Id, cancellationToken);
        var currency = (await RateEndpoints.ReportCurrencyAsync(null, user, visible, settings, cancellationToken))!;
        var scope = new SpendingScope(user.HouseholdId, visible.Select(account => account.Id).ToList());
        var categoryIds = (await categories.ListAsync(user.HouseholdId, cancellationToken)).Select(category => category.Id).ToList();

        var today = Today(time);
        var current = MonthPeriod.Containing(today, preferences.MonthStartDay);
        var previous = current.Add(-1);
        var sameDay = previous.Start.AddDays(today.DayNumber - current.Start.DayNumber);
        var beforeTo = today == current.End || sameDay > previous.End ? previous.End : sameDay;
        var changes = SpendingChanges.Compare(
            await TotalsAsync(previous.Start, beforeTo),
            await TotalsAsync(current.Start, today),
            new RateBook(await rates.LatestAsync(today, cancellationToken)),
            currency,
            today);

        return Results.Ok(new ChangesView(
            current.Start,
            today,
            previous.Start,
            beforeTo,
            AmountChangeView.From(changes.MoneyIn, currency),
            AmountChangeView.From(changes.MoneyOut, currency),
            changes.Categories.Select(change => new CategoryChangeView(change.CategoryId, AmountChangeView.From(change.Spent, currency))).ToList(),
            changes.MissingRates));

        async Task<IReadOnlyList<SpendingTotal>> TotalsAsync(DateOnly from, DateOnly to) =>
        [
            .. await spending.ByCategoryAsync(scope, categoryIds, from, to, preferences.MonthStartDay, cancellationToken),
            .. await spending.UncategorizedAsync(scope, from, to, cancellationToken),
        ];
    }

    private static async Task<IReadOnlyDictionary<int, RateBook>> RatesByMonthAsync(
        IReadOnlyList<Budget> budgets,
        IReadOnlyList<SpendingTotal> totals,
        MonthPeriod last,
        DateOnly today,
        IRateStore rates,
        CancellationToken cancellationToken)
    {
        var budgetCurrencies = budgets.Select(budget => budget.Currency).ToHashSet();
        var months = totals
            .Where(total => budgetCurrencies.Any(currency => currency != total.Currency))
            .Select(total => total.Month)
            .Append(last.Key)
            .Distinct();
        var books = new Dictionary<int, RateBook>();
        foreach (var month in months)
        {
            var end = MonthPeriod.FromKey(month, last.StartDay).End;
            books[month] = new RateBook(await rates.LatestAsync(end < today ? end : today, cancellationToken));
        }

        return books;
    }

    private static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
}
