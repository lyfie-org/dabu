using System.Globalization;
using Dabu.Api.Accounts;
using Dabu.Api.Ledger;
using Dabu.Core.Ledger;
using Dabu.Core.Money;
using Dabu.Core.Recurring;
using Dabu.Core.Rules;
using Dabu.Core.Users;

namespace Dabu.Api.Recurring;

public static class RecurringEndpoints
{
    private const int HistoryDays = 400;

    public static void MapRecurringEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/recurring", ListRecurring);
        app.MapPut("/api/v1/recurring/{id:guid}", SaveRecurring);
        app.MapDelete("/api/v1/recurring/{id:guid}", RemoveRecurring);
        app.MapPost("/api/v1/recurring/dismiss", Dismiss);
        app.MapGet("/api/v1/bills", ListBills);
    }

    private static async Task<IResult> ListRecurring(
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        IRecurringStore recurring,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var accountIds = await OpenAccountIdsAsync(user, accounts, cancellationToken);
        var today = Today(time);
        var items = await recurring.ListAsync(accountIds, cancellationToken);
        var charges = await recurring.ChargesAsync(accountIds, today.AddDays(-HistoryDays), today.AddDays(1), cancellationToken);
        var known = (await recurring.DismissedAsync(accountIds, cancellationToken))
            .Concat(items.Select(item => (item.AccountId, item.PayeeKey)))
            .ToHashSet();
        var views = items.Select(item => View(item, charges, today)).ToList();
        var suggestions = RecurringDetector.Detect(charges, known).Select(CandidateView.From).ToList();
        return Results.Ok(new RecurringPage(views, suggestions));
    }

    private static async Task<IResult> SaveRecurring(
        Guid id,
        RecurringRequest request,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ICategoryStore categories,
        IRecurringStore recurring,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var account = (await accounts.ListVisibleAsync(user.Id, cancellationToken)).FirstOrDefault(candidate => candidate.Id == request.AccountId && candidate.ClosedAt is null);
        if (account is null)
        {
            return Results.Problem("Pick an open account of yours.", statusCode: StatusCodes.Status400BadRequest);
        }

        var currency = Currencies.Find(account.Currency);
        if (!MinorUnits.TryParse(request.Amount.Trim(), currency, out var amount) || amount == 0)
        {
            return Results.Problem($"{request.Amount} is not a valid {currency.Code} amount.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.CategoryId is { } categoryId && (await categories.ListAsync(user.HouseholdId, cancellationToken)).All(category => category.Id != categoryId))
        {
            return Results.Problem("Pick one of your categories.", statusCode: StatusCodes.Status400BadRequest);
        }

        var existing = await recurring.FindAsync(user.HouseholdId, id, cancellationToken);
        if (existing is not null && existing.AccountId != account.Id)
        {
            return Results.Problem("A recurring payment stays with its account.", statusCode: StatusCodes.Status400BadRequest);
        }

        var payeeKey = existing?.PayeeKey ?? PayeeKey.Of(request.PayeeKey) ?? PayeeKey.Of(request.Name);
        if (payeeKey is null)
        {
            return Results.Problem("Name the payee the way it appears on your statements.", statusCode: StatusCodes.Status400BadRequest);
        }

        var item = new RecurringItem(
            id,
            user.HouseholdId,
            account.Id,
            request.Name.Trim(),
            payeeKey,
            request.CategoryId,
            amount,
            account.Currency,
            request.Cadence,
            request.FirstDue,
            request.TolerancePercent ?? existing?.TolerancePercent ?? 0,
            existing?.CreatedAt ?? time.GetUtcNow());
        await recurring.SaveAsync(item, Actors.From(context), cancellationToken);
        var today = Today(time);
        var charges = await recurring.ChargesAsync([account.Id], today.AddDays(-HistoryDays), today.AddDays(1), cancellationToken);
        return Results.Ok(View(item, charges, today));
    }

    private static async Task<IResult> RemoveRecurring(Guid id, HttpContext context, IUserStore users, IAccountStore accounts, IRecurringStore recurring, CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var item = await recurring.FindAsync(user.HouseholdId, id, cancellationToken);
        if (item is null || !(await OpenAccountIdsAsync(user, accounts, cancellationToken)).Contains(item.AccountId))
        {
            return Results.NotFound();
        }

        await recurring.RemoveAsync(user.HouseholdId, id, Actors.From(context), cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> Dismiss(DismissRequest request, HttpContext context, IUserStore users, IAccountStore accounts, IRecurringStore recurring, CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        if (!(await OpenAccountIdsAsync(user, accounts, cancellationToken)).Contains(request.AccountId))
        {
            return Results.NotFound();
        }

        await recurring.DismissAsync(user.HouseholdId, request.AccountId, request.PayeeKey, Actors.From(context), cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> ListBills(
        string? month,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        IRecurringStore recurring,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var today = Today(time);
        var start = new DateOnly(today.Year, today.Month, 1);
        if (month is not null && !DateOnly.TryParseExact($"{month}-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out start))
        {
            return Results.Problem("Ask for a month as YYYY-MM.", statusCode: StatusCodes.Status400BadRequest);
        }

        var end = start.AddMonths(1).AddDays(-1);
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var accountIds = await OpenAccountIdsAsync(user, accounts, cancellationToken);
        var items = await recurring.ListAsync(accountIds, cancellationToken);
        var charges = await recurring.ChargesAsync(accountIds, start.AddDays(-400), end.AddDays(70), cancellationToken);
        var bills = items
            .SelectMany(item => BillCalendar.Between(item, start, end, charges, today))
            .OrderBy(bill => bill.DueOn)
            .ThenBy(bill => bill.Item.Name, StringComparer.OrdinalIgnoreCase)
            .Select(BillView.From)
            .ToList();
        return Results.Ok(bills);
    }

    private static RecurringView View(RecurringItem item, IReadOnlyList<Charge> charges, DateOnly today)
    {
        var bills = BillCalendar.Between(item, today.AddDays(-item.Cadence.Days() * 2), today.AddDays(item.Cadence.Days()), charges, today);
        var last = bills.LastOrDefault(bill => bill.Status == BillStatus.Paid);
        var next = bills.FirstOrDefault(bill => bill.Status is BillStatus.Due or BillStatus.Upcoming);
        return new RecurringView(
            item.Id,
            item.AccountId,
            item.Name,
            item.PayeeKey,
            item.CategoryId,
            AmountView.From(item.Amount, item.Currency),
            item.Cadence,
            item.FirstDue,
            item.TolerancePercent,
            next is null ? null : BillView.From(next),
            last is null ? null : BillView.From(last));
    }

    private static async Task<List<Guid>> OpenAccountIdsAsync(User user, IAccountStore accounts, CancellationToken cancellationToken) =>
        (await accounts.ListVisibleAsync(user.Id, cancellationToken)).Where(account => account.ClosedAt is null).Select(account => account.Id).ToList();

    private static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
}
