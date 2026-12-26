using Dabu.Api.Accounts;
using Dabu.Core.Ledger;
using Dabu.Core.Money;
using Dabu.Core.Statements;
using Dabu.Core.Users;

namespace Dabu.Api.Statements;

public static class StatementEndpoints
{
    public static void MapStatementEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/reconciliation", ListReconciliations);
        app.MapGet("/api/v1/accounts/{id:guid}/reconciliation", GetReconciliation);
        app.MapPost("/api/v1/accounts/{id:guid}/statements", AddStatement);
        app.MapDelete("/api/v1/statements/{id:guid}", RemoveStatement);
    }

    private static async Task<IResult> ListReconciliations(
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        LedgerCheck ledgerCheck,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var views = new List<ReconciliationView>();
        foreach (var account in (await accounts.ListVisibleAsync(user.Id, cancellationToken)).Where(account => account.ClosedAt is null))
        {
            views.Add(ReconciliationView.From(account.Id, await ledgerCheck.ReconcileAsync(account.Id, cancellationToken)));
        }

        return Results.Ok(views);
    }

    private static async Task<IResult> GetReconciliation(
        Guid id,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        LedgerCheck ledgerCheck,
        CancellationToken cancellationToken)
    {
        var account = await VisibleAccountAsync(id, context, users, accounts, cancellationToken);
        return account is null
            ? Results.NotFound()
            : Results.Ok(ReconciliationView.From(account.Id, await ledgerCheck.ReconcileAsync(account.Id, cancellationToken)));
    }

    private static async Task<IResult> AddStatement(
        Guid id,
        StatementRequest request,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        IStatementStore statements,
        LedgerCheck ledgerCheck,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var account = await VisibleAccountAsync(id, context, users, accounts, cancellationToken);
        if (account is null)
        {
            return Results.NotFound();
        }

        var now = time.GetUtcNow();
        if (request.On > DateOnly.FromDateTime(now.UtcDateTime).AddDays(1))
        {
            return Results.Problem("A statement cannot end in the future.", statusCode: StatusCodes.Status400BadRequest);
        }

        var currency = Currencies.Find(account.Currency);
        if (!MinorUnits.TryParse(request.Closing.Trim(), currency, out var closing))
        {
            return Results.Problem($"{request.Closing} is not a valid {currency.Code} amount.", statusCode: StatusCodes.Status400BadRequest);
        }

        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var statement = new Statement(request.Id, user.HouseholdId, account.Id, null, null, request.On, null, closing, account.Currency, user.Id, now);
        if (!await statements.AddAsync(statement, Actors.From(context), cancellationToken))
        {
            return Results.Problem("That statement id is already in use.", statusCode: StatusCodes.Status409Conflict);
        }

        return Results.Created(
            $"/api/v1/accounts/{account.Id}/reconciliation",
            ReconciliationView.From(account.Id, await ledgerCheck.ReconcileAsync(account.Id, cancellationToken)));
    }

    private static async Task<IResult> RemoveStatement(
        Guid id,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        IStatementStore statements,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var statement = await statements.FindAsync(user.HouseholdId, id, cancellationToken);
        if (statement is null || await VisibleAccountAsync(statement.AccountId, context, users, accounts, cancellationToken) is null)
        {
            return Results.NotFound();
        }

        if (statement.BatchId is not null)
        {
            return Results.Problem(
                "This balance came from an imported statement. Discard that import to remove it.",
                statusCode: StatusCodes.Status409Conflict);
        }

        await statements.RemoveAsync(user.HouseholdId, id, Actors.From(context), cancellationToken);
        return Results.NoContent();
    }

    private static async Task<Account?> VisibleAccountAsync(
        Guid id,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        return (await accounts.ListVisibleAsync(user.Id, cancellationToken)).FirstOrDefault(account => account.Id == id);
    }
}
