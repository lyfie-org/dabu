using Dabu.Api.Accounts;
using Dabu.Api.Ledger;
using Dabu.Core.Imports;
using Dabu.Core.Ledger;
using Dabu.Core.Money;
using Dabu.Core.Rules;
using Dabu.Core.Users;

namespace Dabu.Api.Imports;

public static class ReviewEndpoints
{
    public const int SetSize = 25;
    private const int MaxTags = 20;
    private const int MaxPayeeLength = 200;

    public static void MapReviewEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/review", ListWaiting);
        app.MapPost("/api/v1/review/{id:guid}/accept", Accept);
        app.MapPost("/api/v1/review/{id:guid}/transfer", Transfer);
        app.MapPost("/api/v1/review/{id:guid}/link", Link);
        app.MapPost("/api/v1/review/{id:guid}/skip", Skip);
        app.MapPost("/api/v1/review/{id:guid}/restore", Restore);
    }

    private static async Task<IResult> ListWaiting(
        int? limit,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        IImportStore imports,
        IRuleStore rules,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var visible = (await accounts.ListVisibleAsync(user.Id, cancellationToken)).Select(account => account.Id).ToList();
        var pending = await imports.PendingAsync(user.HouseholdId, visible, Math.Clamp(limit ?? SetSize, 1, SetSize), cancellationToken);
        var engine = new RuleEngine(await rules.ListAsync(user.HouseholdId, cancellationToken));
        var learned = await rules.LearnedAsync(
            user.HouseholdId,
            pending.Rows.Select(row => PayeeKey.Of(row.Payee)).OfType<string>().Distinct().ToList(),
            cancellationToken);
        var batches = new Dictionary<Guid, ImportBatch>();
        var rows = new List<ReviewRow>(pending.Rows.Count);
        foreach (var row in pending.Rows)
        {
            if (!batches.TryGetValue(row.BatchId, out var batch))
            {
                batch = (await imports.FindBatchAsync(user.HouseholdId, row.BatchId, cancellationToken))!;
                batches[row.BatchId] = batch;
            }

            var transfers = await imports.TransferCandidatesAsync(row, visible, cancellationToken);
            var matches = await imports.LedgerMatchesAsync(row, cancellationToken);
            rows.Add(new ReviewRow(
                row.Id,
                row.BatchId,
                row.AccountId,
                batch.FileName,
                batch.Source == BatchSource.Alert,
                row.LineNumber,
                row.BookedOn!.Value,
                AmountView.From(row.MinorUnits!.Value, row.Currency),
                row.Payee,
                row.Memo,
                row.Reference,
                transfers.Select(TransferCandidate.From).ToList(),
                matches.Select(match => new LedgerMatchView(match.EntryId, match.BookedOn, match.Payee)).ToList(),
                Suggest(row, engine, learned)));
        }

        return Results.Ok(new ReviewPage(pending.Waiting, rows));
    }

    private static Suggestion? Suggest(ImportRow row, RuleEngine engine, IReadOnlyDictionary<string, LearnedChoice> learned)
    {
        var currency = Currencies.Find(row.Currency);
        var amount = row.MinorUnits!.Value / (decimal)Math.Pow(10, currency.Exponent);
        var outcome = engine.Apply(new RuleSubject(row.Payee, row.AccountId, amount));
        var choice = PayeeKey.Of(row.Payee) is { } key ? learned.GetValueOrDefault(key) : null;
        if (outcome.Applied.Count == 0 && choice is null)
        {
            return null;
        }

        var learnedCategory = outcome.CategoryId is null ? choice?.CategoryId : null;
        var learnedPayee = outcome.Payee is null ? choice?.Payee : null;
        return new Suggestion(
            outcome.Payee ?? learnedPayee,
            outcome.CategoryId ?? learnedCategory,
            outcome.Tags,
            outcome.Applied.Select(rule => rule.Name).ToList(),
            learnedCategory is not null || learnedPayee is not null ? choice!.Uses : null);
    }

    private static async Task<IResult> Accept(
        Guid id,
        AcceptRequest request,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ICategoryStore categories,
        IImportStore imports,
        IRuleStore rules,
        IEntryStore entries,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var access = await LedgerAccess.LoadAsync(context, users, accounts, categories, cancellationToken);
        var row = await VisibleRowAsync(id, access, imports, cancellationToken);
        if (row is null)
        {
            return Results.NotFound();
        }

        var currency = Currencies.Find(row.Currency);
        var lines = new List<EntryLine> { new(row.AccountId, null, MinorUnits.Format(row.MinorUnits!.Value, currency), null) };
        if (request.Split is { Count: > 0 } split)
        {
            var parts = new List<long>();
            foreach (var part in split)
            {
                if (!MinorUnits.TryParse(part.Amount, currency, out var minorUnits) || minorUnits == 0)
                {
                    return Results.Problem($"{part.Amount} is not a valid {currency.Code} amount.", statusCode: StatusCodes.Status400BadRequest);
                }

                parts.Add(minorUnits);
                lines.Add(new EntryLine(null, part.CategoryId, MinorUnits.Format(-minorUnits, currency), null));
            }

            if (parts.Sum() != row.MinorUnits)
            {
                return Results.Problem(
                    $"The split adds up to {MinorUnits.Format(parts.Sum(), currency)}, but the row is {MinorUnits.Format(row.MinorUnits.Value, currency)}.",
                    statusCode: StatusCodes.Status400BadRequest);
            }
        }
        else
        {
            lines.Add(new EntryLine(null, request.CategoryId, MinorUnits.Format(-row.MinorUnits.Value, currency), null));
        }

        var tags = (request.Tags ?? []).Select(tag => tag.Trim()).Where(tag => tag.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (tags.Count > MaxTags)
        {
            return Results.Problem($"Use up to {MaxTags} tags.", statusCode: StatusCodes.Status400BadRequest);
        }

        var decision = new Decision([row.Id], request.EntryId, row, request.Payee, request.Memo, tags, lines);
        var (result, recorded) = await RecordAsync(decision, access, context, imports, entries, time, cancellationToken);
        if (recorded && PayeeKey.Of(row.Payee) is { } key)
        {
            var categoryId = request.Split is { Count: > 0 } ? null : request.CategoryId;
            await rules.LearnAsync(access.User.HouseholdId, key, MappedStatement.Clean(request.Payee) ?? row.Payee, categoryId, cancellationToken);
        }

        return result;
    }

    private static async Task<IResult> Transfer(
        Guid id,
        TransferRequest request,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ICategoryStore categories,
        IImportStore imports,
        IEntryStore entries,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var access = await LedgerAccess.LoadAsync(context, users, accounts, categories, cancellationToken);
        var row = await VisibleRowAsync(id, access, imports, cancellationToken);
        if (row is null)
        {
            return Results.NotFound();
        }

        if ((request.OtherRowId is null) == (request.AccountId is null))
        {
            return Results.Problem("Pick the other account, or the matching row from its statement.", statusCode: StatusCodes.Status400BadRequest);
        }

        var currency = Currencies.Find(row.Currency);
        var lines = new List<EntryLine> { new(row.AccountId, null, MinorUnits.Format(row.MinorUnits!.Value, currency), null) };
        var rowIds = new List<Guid> { row.Id };
        if (request.OtherRowId is { } otherRowId)
        {
            var other = await VisibleRowAsync(otherRowId, access, imports, cancellationToken);
            if (other is null || other.AccountId == row.AccountId || other.Status != ImportRowStatus.Pending)
            {
                return Results.Problem("The other row is not waiting for review in another account.", statusCode: StatusCodes.Status400BadRequest);
            }

            lines.Add(new EntryLine(other.AccountId, null, MinorUnits.Format(other.MinorUnits!.Value, Currencies.Find(other.Currency)), null));
            rowIds.Add(other.Id);
        }
        else
        {
            if (!access.OpenAccounts.TryGetValue(request.AccountId!.Value, out var account) || account.Id == row.AccountId)
            {
                return Results.Problem("Pick another open account of yours.", statusCode: StatusCodes.Status400BadRequest);
            }

            if (account.Currency != row.Currency)
            {
                return Results.Problem(
                    $"{account.Name} holds {account.Currency}. Import its statement and pick the matching row, so both amounts are known.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            lines.Add(new EntryLine(account.Id, null, MinorUnits.Format(-row.MinorUnits.Value, currency), null));
        }

        var decision = new Decision(rowIds, request.EntryId, row, request.Payee, request.Memo, [], lines);
        return (await RecordAsync(decision, access, context, imports, entries, time, cancellationToken)).Result;
    }

    private static async Task<IResult> Link(
        Guid id,
        LinkRequest request,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ICategoryStore categories,
        IImportStore imports,
        IEntryStore entries,
        CancellationToken cancellationToken)
    {
        var access = await LedgerAccess.LoadAsync(context, users, accounts, categories, cancellationToken);
        var row = await VisibleRowAsync(id, access, imports, cancellationToken);
        var entry = await entries.FindAsync(access.User.HouseholdId, request.EntryId, cancellationToken);
        if (row is null || entry is null || !access.CanSee(entry))
        {
            return Results.NotFound();
        }

        return Decided(await imports.LinkAsync(row.Id, entry.Id, Actors.From(context), cancellationToken));
    }

    private static async Task<IResult> Skip(
        Guid id,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ICategoryStore categories,
        IImportStore imports,
        CancellationToken cancellationToken)
    {
        var access = await LedgerAccess.LoadAsync(context, users, accounts, categories, cancellationToken);
        var row = await VisibleRowAsync(id, access, imports, cancellationToken);
        return row is null ? Results.NotFound() : Decided(await imports.SkipAsync(row.Id, Actors.From(context), cancellationToken));
    }

    private static async Task<IResult> Restore(
        Guid id,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ICategoryStore categories,
        IImportStore imports,
        CancellationToken cancellationToken)
    {
        var access = await LedgerAccess.LoadAsync(context, users, accounts, categories, cancellationToken);
        var row = await VisibleRowAsync(id, access, imports, cancellationToken);
        if (row is null)
        {
            return Results.NotFound();
        }

        return await imports.RestoreAsync(row.Id, Actors.From(context), cancellationToken) switch
        {
            ImportWriteOutcome.Done or ImportWriteOutcome.AlreadyDone => Results.NoContent(),
            ImportWriteOutcome.Stale => Results.Problem(
                "The entry was changed after it was accepted, so it stays. Delete it from the ledger if it is wrong.",
                statusCode: StatusCodes.Status409Conflict),
            _ => Results.NotFound(),
        };
    }

    private static async Task<(IResult Result, bool Recorded)> RecordAsync(
        Decision decision,
        LedgerAccess access,
        HttpContext context,
        IImportStore imports,
        IEntryStore entries,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var plan = LedgerRules.Plan(decision.Lines, access.OpenAccounts, access.CategoryIds, () => Guid.CreateVersion7(now));
        if (plan.Error is { } error)
        {
            return (Results.Problem(error, statusCode: StatusCodes.Status400BadRequest), false);
        }

        var row = decision.Row;
        var entry = new Entry(
            decision.EntryId,
            access.User.HouseholdId,
            row.BookedOn!.Value,
            Shorten(MappedStatement.Clean(decision.Payee) ?? row.Payee),
            MappedStatement.Clean(decision.Memo) ?? row.Memo,
            1,
            access.User.Id,
            now,
            now,
            plan.Postings,
            decision.Tags);
        var outcome = await imports.AcceptAsync(decision.RowIds, entry, Actors.From(context), cancellationToken);
        if (outcome is not (ImportWriteOutcome.Done or ImportWriteOutcome.AlreadyDone))
        {
            return (Decided(outcome), false);
        }

        var saved = await entries.FindAsync(access.User.HouseholdId, entry.Id, cancellationToken);
        Revisions.Tag(context.Response, saved!.Revision);
        return outcome == ImportWriteOutcome.Done
            ? (Results.Created($"/api/v1/entries/{entry.Id}", EntryView.From(saved)), true)
            : (Results.Ok(EntryView.From(saved)), false);
    }

    private static IResult Decided(ImportWriteOutcome outcome) => outcome switch
    {
        ImportWriteOutcome.Done or ImportWriteOutcome.AlreadyDone => Results.NoContent(),
        ImportWriteOutcome.Stale => Results.Problem("This row was already reviewed, or the entry no longer matches it.", statusCode: StatusCodes.Status409Conflict),
        _ => Results.NotFound(),
    };

    private static async Task<ImportRow?> VisibleRowAsync(Guid id, LedgerAccess access, IImportStore imports, CancellationToken cancellationToken)
    {
        var row = await imports.FindRowAsync(access.User.HouseholdId, id, cancellationToken);
        return row is not null && row.Status != ImportRowStatus.Unreadable && access.Accounts.Any(account => account.Id == row.AccountId) ? row : null;
    }

    private static string? Shorten(string? payee) => payee is { Length: > MaxPayeeLength } ? payee[..MaxPayeeLength] : payee;

    private sealed record Decision(
        IReadOnlyList<Guid> RowIds,
        Guid EntryId,
        ImportRow Row,
        string? Payee,
        string? Memo,
        IReadOnlyList<string> Tags,
        IReadOnlyList<EntryLine> Lines);
}
