using System.ComponentModel.DataAnnotations;
using Dabu.Api.Accounts;
using Dabu.Core.Ledger;
using Dabu.Core.Money;
using Dabu.Core.Users;

namespace Dabu.Api.Ledger;

public static class HoldingEndpoints
{
    public static void MapHoldingEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/accounts/{accountId:guid}/holdings", ListHoldings);
        app.MapPut("/api/v1/accounts/{accountId:guid}/holdings/{id:guid}", SaveHolding);
        app.MapDelete("/api/v1/accounts/{accountId:guid}/holdings/{id:guid}", RemoveHolding);
    }

    private static async Task<IResult> ListHoldings(
        Guid accountId,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        IHoldingStore holdings,
        CancellationToken cancellationToken)
    {
        var account = await VisibleAccountAsync(accountId, context, users, accounts, cancellationToken);
        if (account is null)
        {
            return Results.NotFound();
        }

        var currency = Currencies.Find(account.Currency);
        return Results.Ok((await holdings.ListAsync([accountId], cancellationToken)).Select(holding => HoldingView.From(holding, currency)));
    }

    private static async Task<IResult> SaveHolding(
        Guid accountId,
        Guid id,
        HoldingRequest request,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        IHoldingStore holdings,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var account = await VisibleAccountAsync(accountId, context, users, accounts, cancellationToken);
        if (account is null)
        {
            return Results.NotFound();
        }

        if (!FixedPoint.TryParse(request.Quantity, FixedPoint.QuantityScale, out var quantity)
            || !FixedPoint.TryParse(request.Price, FixedPoint.QuantityScale, out var price))
        {
            return Results.Problem(
                $"Enter the quantity and the price as numbers with up to {FixedPoint.QuantityScale} decimal places.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var existing = await holdings.FindAsync(id, cancellationToken);
        if (existing is not null && existing.AccountId != accountId)
        {
            return Results.Problem("That holding id belongs to another account.", statusCode: StatusCodes.Status409Conflict);
        }

        var holding = new Holding(id, accountId, request.Name.Trim(), quantity, price, request.PricedOn, time.GetUtcNow());
        await holdings.SaveAsync(holding, Actors.From(context), cancellationToken);
        return Results.Ok(HoldingView.From(holding, Currencies.Find(account.Currency)));
    }

    private static async Task<IResult> RemoveHolding(
        Guid accountId,
        Guid id,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        IHoldingStore holdings,
        CancellationToken cancellationToken)
    {
        var account = await VisibleAccountAsync(accountId, context, users, accounts, cancellationToken);
        if (account is null || !await holdings.RemoveAsync(accountId, id, Actors.From(context), cancellationToken))
        {
            return Results.NotFound();
        }

        return Results.NoContent();
    }

    private static async Task<Account?> VisibleAccountAsync(
        Guid accountId,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        return (await accounts.ListVisibleAsync(user.Id, cancellationToken)).FirstOrDefault(account => account.Id == accountId);
    }

    public sealed record HoldingRequest(
        [Required, StringLength(80, MinimumLength = 1)] string Name,
        [Required, StringLength(32)] string Quantity,
        [Required, StringLength(32)] string Price,
        DateOnly PricedOn);

    private sealed record HoldingView(Guid Id, string Name, string Quantity, string Price, DateOnly PricedOn, AmountView Value)
    {
        public static HoldingView From(Holding holding, Currency currency) =>
            new(
                holding.Id,
                holding.Name,
                FixedPoint.Format(holding.QuantityScaled, FixedPoint.QuantityScale),
                FixedPoint.Format(holding.PriceScaled, FixedPoint.QuantityScale),
                holding.PricedOn,
                AmountView.From(holding.ValueIn(currency), currency.Code));
    }
}
