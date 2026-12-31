using Dabu.Api.Accounts;
using Dabu.Api.Ledger;
using Dabu.Api.Rates;
using Dabu.Core.Budgets;
using Dabu.Core.Forecasting;
using Dabu.Core.Ledger;
using Dabu.Core.Money;
using Dabu.Core.Recurring;
using Dabu.Core.Settings;
using Dabu.Core.Users;

namespace Dabu.Api.Forecasting;

public static class ForecastEndpoints
{
    private const int LongestDays = 90;
    private const int HistoryDays = 120;

    public static void MapForecastEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/forecast", GetForecast);
    }

    private static async Task<IResult> GetForecast(
        int? days,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ICategoryStore categories,
        ISettingsStore settings,
        IRecurringStore recurring,
        ISpendingStore spending,
        IRateStore rates,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var length = days ?? Forecast.WindowDays;
        if (length is < 1 or > LongestDays)
        {
            return Results.Problem($"A forecast covers 1 to {LongestDays} days.", statusCode: StatusCodes.Status400BadRequest);
        }

        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var visible = await accounts.ListVisibleAsync(user.Id, cancellationToken);
        var currency = (await RateEndpoints.ReportCurrencyAsync(null, user, visible, settings, cancellationToken))!;
        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var book = new RateBook(await rates.LatestAsync(today, cancellationToken));
        var cash = visible
            .Where(account => account.ClosedAt is null && account.Kind is AccountKind.Bank or AccountKind.Card or AccountKind.Cash)
            .Select(account => account.Id)
            .ToList();

        var charges = await recurring.ChargesAsync(cash, today.AddDays(-HistoryDays), today, cancellationToken);
        var payments = charges.Where(charge => charge.PayeeKey is not null).ToList();
        var betweenOwnAccounts = charges.GroupBy(charge => charge.EntryId).Where(entry => entry.Count() > 1).Select(entry => entry.Key).ToHashSet();
        var items = await recurring.ListAsync(cash, cancellationToken);
        var ownTransfers = items.Where(item => IsOwnTransfer(item, charges, betweenOwnAccounts)).ToList();
        var bills = items
            .Except(ownTransfers)
            .SelectMany(item => BillCalendar.Between(item, today.AddDays(-item.Cadence.Window()), today.AddDays(length), charges, today));

        var scope = new SpendingScope(user.HouseholdId, visible.Select(account => account.Id).ToList());
        var categoryIds = (await categories.ListAsync(user.HouseholdId, cancellationToken)).Select(category => category.Id).ToList();
        var regular = items.Select(item => (item.AccountId, item.PayeeKey)).ToHashSet();
        var everydayWindows = new List<long>();
        if (payments.Count > 0)
        {
            var firstPayment = payments.Min(payment => payment.BookedOn);
            for (var windowEnd = today.AddDays(-1); everydayWindows.Count < Forecast.LongestHistory; windowEnd = windowEnd.AddDays(-Forecast.WindowDays))
            {
                var windowStart = windowEnd.AddDays(1 - Forecast.WindowDays);
                if (windowStart < firstPayment)
                {
                    break;
                }

                everydayWindows.Add(await EverydaySpendingAsync(windowStart, windowEnd));
            }
        }

        var balances = (await accounts.BalancesAsync(cash, cancellationToken)).Select(balance => (balance.Currency, balance.MinorUnits));
        var report = Forecast.Project(balances, bills, Forecast.Everyday(everydayWindows), book, currency, today, length);
        return Results.Ok(ForecastView.From(report, ownTransfers));

        async Task<long> EverydaySpendingAsync(DateOnly from, DateOnly to)
        {
            var spent = SpendingChanges.Compare(
                [],
                [
                    .. await spending.ByCategoryAsync(scope, categoryIds, from, to, 1, cancellationToken),
                    .. await spending.UncategorizedAsync(scope, from, to, cancellationToken),
                ],
                book,
                currency,
                today).MoneyOut.Now;
            var regularSpending = charges
                .Where(charge => charge.BookedOn >= from && charge.BookedOn <= to && charge is { Amount: < 0, Transfer: false, PayeeKey: not null }
                    && regular.Contains((charge.AccountId, charge.PayeeKey)))
                .Sum(charge => book.Convert(-charge.Amount, charge.Currency, currency, today)?.MinorUnits ?? 0);
            return Math.Max(0, spent - regularSpending);
        }
    }

    private static bool IsOwnTransfer(RecurringItem item, IReadOnlyList<Charge> charges, HashSet<Guid> betweenOwnAccounts) =>
        charges
            .Where(charge => charge.AccountId == item.AccountId && charge.PayeeKey == item.PayeeKey)
            .MaxBy(charge => charge.BookedOn) is { } latest && betweenOwnAccounts.Contains(latest.EntryId);
}
