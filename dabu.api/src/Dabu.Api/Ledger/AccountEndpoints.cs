using Dabu.Api.Accounts;
using Dabu.Core.Ledger;
using Dabu.Core.Money;
using Dabu.Core.Users;

namespace Dabu.Api.Ledger;

public static class AccountEndpoints
{
    private const string OpeningPayee = "Opening balance";

    public static void MapLedgerAccountEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/currencies", () => Currencies.All.Select(currency => new CurrencyView(currency.Code, currency.Exponent, currency.Name)));

        app.MapGet("/api/v1/accounts", ListAccounts);
        app.MapPost("/api/v1/accounts", CreateAccount);
        app.MapPut("/api/v1/accounts/{id:guid}", ChangeAccount);
        app.MapPost("/api/v1/accounts/{id:guid}/shares", ShareAccount);
        app.MapDelete("/api/v1/accounts/{id:guid}/shares/{userId:guid}", UnshareAccount);
    }

    private static async Task<IEnumerable<AccountView>> ListAccounts(
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var visible = await accounts.ListVisibleAsync(user.Id, cancellationToken);
        var balances = (await accounts.BalancesAsync(visible.Select(account => account.Id).ToList(), cancellationToken))
            .ToLookup(balance => balance.AccountId);
        return visible.Select(account => AccountView.From(account, user.Id, balances[account.Id]));
    }

    private static async Task<IResult> CreateAccount(
        NewAccountRequest request,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        if (!Currencies.TryFind(request.Currency, out var currency))
        {
            return Results.Problem($"{request.Currency} is not a currency Dabu knows.", statusCode: StatusCodes.Status400BadRequest);
        }

        long openingUnits = 0;
        if (request.OpeningBalance is { } opening && !MinorUnits.TryParse(opening, currency, out openingUnits))
        {
            return Results.Problem($"{opening} is not a valid {currency.Code} amount.", statusCode: StatusCodes.Status400BadRequest);
        }

        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var now = time.GetUtcNow();
        var account = new Account(
            request.Id,
            user.HouseholdId,
            user.Id,
            request.Name.Trim(),
            Enum.Parse<AccountKind>(request.Kind, ignoreCase: true),
            currency.Code,
            now,
            null);
        var openingEntry = openingUnits == 0
            ? null
            : new Entry(
                Guid.CreateVersion7(now),
                user.HouseholdId,
                request.OpeningOn ?? DateOnly.FromDateTime(now.UtcDateTime),
                OpeningPayee,
                null,
                1,
                user.Id,
                now,
                now,
                LedgerRules.Opening(account, openingUnits, () => Guid.CreateVersion7(now)),
                []);

        var outcome = await accounts.CreateAsync(account, openingEntry, Actors.From(context), cancellationToken);
        return outcome switch
        {
            EntryWriteOutcome.Created => Results.Created(
                $"/api/v1/accounts/{account.Id}",
                AccountView.From(account, user.Id, openingEntry is null ? [] : [new AccountBalance(account.Id, account.Currency, openingUnits)])),
            EntryWriteOutcome.AlreadyExists => Results.Ok(await ViewAsync(accounts, account.Id, user.Id, cancellationToken)),
            _ => Results.Problem("That account id is already in use.", statusCode: StatusCodes.Status409Conflict),
        };
    }

    private static async Task<IResult> ChangeAccount(
        Guid id,
        AccountChangeRequest request,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var account = await accounts.FindAsync(id, cancellationToken);
        if (account is null || account.OwnerId != user.Id)
        {
            return Results.NotFound();
        }

        await accounts.UpdateAsync(id, request.Name.Trim(), request.Closed, Actors.From(context), cancellationToken);
        return Results.Ok(await ViewAsync(accounts, id, user.Id, cancellationToken));
    }

    private static async Task<IResult> ShareAccount(
        Guid id,
        ShareRequest request,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var account = await accounts.FindAsync(id, cancellationToken);
        if (account is null || account.OwnerId != user.Id)
        {
            return Results.NotFound();
        }

        var partner = await users.FindByIdAsync(request.UserId, cancellationToken);
        if (partner is null || partner.HouseholdId != user.HouseholdId || partner.Id == user.Id)
        {
            return Results.Problem("You can share an account only with someone else in your household.", statusCode: StatusCodes.Status400BadRequest);
        }

        await accounts.ShareAsync(id, partner.Id, Actors.From(context), cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> UnshareAccount(
        Guid id,
        Guid userId,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var account = await accounts.FindAsync(id, cancellationToken);
        if (account is null || account.OwnerId != user.Id)
        {
            return Results.NotFound();
        }

        await accounts.UnshareAsync(id, userId, Actors.From(context), cancellationToken);
        return Results.NoContent();
    }

    private static async Task<AccountView> ViewAsync(IAccountStore accounts, Guid id, Guid userId, CancellationToken cancellationToken)
    {
        var account = await accounts.FindAsync(id, cancellationToken)
            ?? throw new InvalidOperationException($"Account {id} disappeared while it was being read.");
        var balances = await accounts.BalancesAsync([id], cancellationToken);
        return AccountView.From(account, userId, balances);
    }
}
