using System.Globalization;
using Dabu.Api.Accounts;
using Dabu.Core.Ledger;
using Dabu.Core.Users;

namespace Dabu.Api.Ledger;

public static class EntryEndpoints
{
    private const int MaxPageSize = 200;
    private const int DefaultPageSize = 50;
    private const int MaxTags = 20;
    private const int MaxTagLength = 40;
    private static readonly DateOnly EarliestDate = new(1900, 1, 1);
    private static readonly DateOnly LatestDate = new(2199, 12, 31);

    public static void MapEntryEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/entries", CreateEntry);
        app.MapGet("/api/v1/entries/{id:guid}", GetEntry);
        app.MapPut("/api/v1/entries/{id:guid}", ChangeEntry);
        app.MapDelete("/api/v1/entries/{id:guid}", DeleteEntry);
        app.MapGet("/api/v1/entries/{id:guid}/revisions", ListRevisions);
        app.MapGet("/api/v1/accounts/{id:guid}/entries", ListAccountEntries);
    }

    private static async Task<IResult> CreateEntry(
        EntryRequest request,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ICategoryStore categories,
        IEntryStore entries,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var access = await LedgerAccess.LoadAsync(context, users, accounts, categories, cancellationToken);
        var (entry, problem) = Build(request, access, time.GetUtcNow());
        if (entry is null)
        {
            return problem!;
        }

        switch (await entries.CreateAsync(entry, Actors.From(context), cancellationToken))
        {
            case EntryWriteOutcome.Created:
                Revisions.Tag(context.Response, entry.Revision);
                return Results.Created($"/api/v1/entries/{entry.Id}", EntryView.From(entry));
            case EntryWriteOutcome.AlreadyExists:
                var existing = await entries.FindAsync(access.User.HouseholdId, entry.Id, cancellationToken);
                if (existing is null || !access.CanSee(existing))
                {
                    return Results.Problem("That entry id is already in use.", statusCode: StatusCodes.Status409Conflict);
                }

                Revisions.Tag(context.Response, existing.Revision);
                return Results.Ok(EntryView.From(existing));
            default:
                return Results.Problem("That entry id is already in use.", statusCode: StatusCodes.Status409Conflict);
        }
    }

    private static async Task<IResult> GetEntry(
        Guid id,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ICategoryStore categories,
        IEntryStore entries,
        CancellationToken cancellationToken)
    {
        var access = await LedgerAccess.LoadAsync(context, users, accounts, categories, cancellationToken);
        var entry = await entries.FindAsync(access.User.HouseholdId, id, cancellationToken);
        if (entry is null || !access.CanSee(entry))
        {
            return Results.NotFound();
        }

        Revisions.Tag(context.Response, entry.Revision);
        return Results.Ok(EntryView.From(entry));
    }

    private static async Task<IResult> ChangeEntry(
        Guid id,
        EntryRequest request,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ICategoryStore categories,
        IEntryStore entries,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        if (Revisions.FromIfMatch(context.Request) is not { } expectedRevision)
        {
            return Revisions.Required;
        }

        if (request.Id != id)
        {
            return Results.Problem("The entry id in the body does not match the address.", statusCode: StatusCodes.Status400BadRequest);
        }

        var access = await LedgerAccess.LoadAsync(context, users, accounts, categories, cancellationToken);
        var existing = await entries.FindAsync(access.User.HouseholdId, id, cancellationToken);
        if (existing is null || !access.CanSee(existing))
        {
            return Results.NotFound();
        }

        var (entry, problem) = Build(request, access, time.GetUtcNow());
        if (entry is null)
        {
            return problem!;
        }

        switch (await entries.UpdateAsync(entry, expectedRevision, Actors.From(context), cancellationToken))
        {
            case EntryWriteOutcome.Updated:
                var updated = await entries.FindAsync(access.User.HouseholdId, id, cancellationToken);
                Revisions.Tag(context.Response, updated!.Revision);
                return Results.Ok(EntryView.From(updated));
            case EntryWriteOutcome.Stale:
                return Revisions.Stale;
            default:
                return Results.NotFound();
        }
    }

    private static async Task<IResult> DeleteEntry(
        Guid id,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ICategoryStore categories,
        IEntryStore entries,
        CancellationToken cancellationToken)
    {
        if (Revisions.FromIfMatch(context.Request) is not { } expectedRevision)
        {
            return Revisions.Required;
        }

        var access = await LedgerAccess.LoadAsync(context, users, accounts, categories, cancellationToken);
        var existing = await entries.FindAsync(access.User.HouseholdId, id, cancellationToken);
        if (existing is null || !access.CanSee(existing))
        {
            return Results.NotFound();
        }

        return await entries.DeleteAsync(access.User.HouseholdId, id, expectedRevision, Actors.From(context), cancellationToken) switch
        {
            EntryWriteOutcome.Deleted => Results.NoContent(),
            EntryWriteOutcome.Stale => Revisions.Stale,
            _ => Results.NotFound(),
        };
    }

    private static async Task<IResult> ListRevisions(
        Guid id,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ICategoryStore categories,
        IEntryStore entries,
        CancellationToken cancellationToken)
    {
        var access = await LedgerAccess.LoadAsync(context, users, accounts, categories, cancellationToken);
        var entry = await entries.FindAsync(access.User.HouseholdId, id, cancellationToken);
        if (entry is null || !access.CanSee(entry))
        {
            return Results.NotFound();
        }

        var revisions = await entries.RevisionsAsync(access.User.HouseholdId, id, cancellationToken);
        return Results.Ok(revisions.Select(revision => new RevisionView(revision.Revision, revision.Change, revision.RecordedAt, revision.RecordedBy)));
    }

    private static async Task<IResult> ListAccountEntries(
        Guid id,
        string? before,
        int? limit,
        DateOnly? from,
        DateOnly? to,
        string? category,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ICategoryStore categories,
        IEntryStore entries,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var visible = await accounts.ListVisibleAsync(user.Id, cancellationToken);
        if (visible.All(account => account.Id != id))
        {
            return Results.NotFound();
        }

        var cursor = before is null ? null : ParseCursor(before);
        if (before is not null && cursor is null)
        {
            return Results.Problem("Use the cursor from the previous page.", statusCode: StatusCodes.Status400BadRequest);
        }

        var filter = await FilterAsync(from, to, category, user.HouseholdId, categories, cancellationToken);
        if (filter is null)
        {
            return Results.Problem("Filter by a category id or by uncategorized.", statusCode: StatusCodes.Status400BadRequest);
        }

        var pageSize = Math.Clamp(limit ?? DefaultPageSize, 1, MaxPageSize);
        var page = await entries.ListForAccountAsync(id, filter, cursor, pageSize, cancellationToken);
        var next = page.Count == pageSize ? $"{page[^1].BookedOn:yyyy-MM-dd}~{page[^1].Id}" : null;
        var account = visible.Single(item => item.Id == id);
        var balanceAfterFirst = page.Count == 0 || !filter.IsEmpty
            ? null
            : AmountView.From(await entries.BalanceThroughAsync(id, new EntryCursor(page[0].BookedOn, page[0].Id), cancellationToken), account.Currency);
        return Results.Ok(new EntryPage(page.Select(EntryView.From).ToList(), next, balanceAfterFirst));
    }

    private static (Entry? Entry, IResult? Problem) Build(EntryRequest request, LedgerAccess access, DateTimeOffset now)
    {
        if (request.BookedOn < EarliestDate || request.BookedOn > LatestDate)
        {
            return (null, Results.Problem("Pick a date between 1900 and 2199.", statusCode: StatusCodes.Status400BadRequest));
        }

        var tags = (request.Tags ?? []).Select(tag => tag.Trim()).Where(tag => tag.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (tags.Count > MaxTags || tags.Any(tag => tag.Length > MaxTagLength))
        {
            return (null, Results.Problem($"Use up to {MaxTags} tags of up to {MaxTagLength} characters.", statusCode: StatusCodes.Status400BadRequest));
        }

        var lines = request.Lines.Select(line => new EntryLine(line.AccountId, line.CategoryId, line.Amount, line.Currency)).ToList();
        var plan = LedgerRules.Plan(lines, access.OpenAccounts, access.CategoryIds, () => Guid.CreateVersion7(now));
        if (plan.Error is { } error)
        {
            return (null, Results.Problem(error, statusCode: StatusCodes.Status400BadRequest));
        }

        var entry = new Entry(
            request.Id,
            access.User.HouseholdId,
            request.BookedOn,
            Blank(request.Payee),
            Blank(request.Memo),
            1,
            access.User.Id,
            now,
            now,
            plan.Postings,
            tags);
        return (entry, null);
    }

    private static async Task<EntryFilter?> FilterAsync(
        DateOnly? from,
        DateOnly? to,
        string? category,
        Guid householdId,
        ICategoryStore categories,
        CancellationToken cancellationToken)
    {
        if (category is null)
        {
            return new EntryFilter(from, to, [], false);
        }

        if (category == "uncategorized")
        {
            return new EntryFilter(from, to, [], true);
        }

        if (!Guid.TryParse(category, out var categoryId))
        {
            return null;
        }

        var all = await categories.ListAsync(householdId, cancellationToken);
        var included = new HashSet<Guid> { categoryId };
        var added = true;
        while (added)
        {
            var children = all.Where(item => item.ParentId is { } parent && included.Contains(parent) && !included.Contains(item.Id)).ToList();
            included.UnionWith(children.Select(item => item.Id));
            added = children.Count > 0;
        }

        return new EntryFilter(from, to, included, false);
    }

    private static EntryCursor? ParseCursor(string cursor)
    {
        var parts = cursor.Split('~');
        return parts.Length == 2
            && DateOnly.TryParseExact(parts[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var bookedOn)
            && Guid.TryParse(parts[1], out var entryId)
                ? new EntryCursor(bookedOn, entryId)
                : null;
    }

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private sealed record EntryPage(IReadOnlyList<EntryView> Entries, string? Next, AmountView? BalanceAfterFirst);
}
