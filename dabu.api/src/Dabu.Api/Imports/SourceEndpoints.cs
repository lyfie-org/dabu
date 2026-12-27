using Dabu.Api.Accounts;
using Dabu.Api.Ledger;
using Dabu.Core.Imports;
using Dabu.Core.Ledger;
using Dabu.Core.Users;

namespace Dabu.Api.Imports;

public static class SourceEndpoints
{
    public static void MapSourceEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/entries/{id:guid}/sources", EntrySources);
        app.MapGet("/api/v1/accounts/{id:guid}/sources", AccountSourceSummary);
    }

    private static async Task<IResult> EntrySources(
        Guid id,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ICategoryStore categories,
        IEntryStore entries,
        IImportStore imports,
        CancellationToken cancellationToken)
    {
        var access = await LedgerAccess.LoadAsync(context, users, accounts, categories, cancellationToken);
        var entry = await entries.FindAsync(access.User.HouseholdId, id, cancellationToken);
        if (entry is null || !access.CanSee(entry))
        {
            return Results.NotFound();
        }

        var sources = await imports.SourcesOfEntryAsync(access.User.HouseholdId, id, cancellationToken);
        return Results.Ok(sources.Select(SourceView.From));
    }

    private static async Task<IResult> AccountSourceSummary(
        Guid id,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        IEntryStore entries,
        IImportStore imports,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        if ((await accounts.ListVisibleAsync(user.Id, cancellationToken)).All(account => account.Id != id))
        {
            return Results.NotFound();
        }

        var total = (await entries.MonthTotalsAsync(user.HouseholdId, cancellationToken))
            .Where(month => month.TargetId == id && month.TargetKind == "account")
            .Sum(month => month.Postings);
        var imported = await imports.ImportedEntryCountAsync(id, cancellationToken);
        var batches = await imports.ListBatchesAsync([id], cancellationToken);
        return Results.Ok(new AccountSources(
            imported,
            total - imported,
            batches.Count(batch => batch.Source == BatchSource.Alert),
            batches.Where(batch => batch.Source == BatchSource.File).Select(BatchView.From).ToList()));
    }
}
