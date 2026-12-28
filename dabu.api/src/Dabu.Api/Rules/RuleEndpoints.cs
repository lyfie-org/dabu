using Dabu.Api.Accounts;
using Dabu.Core.Imports;
using Dabu.Core.Ledger;
using Dabu.Core.Money;
using Dabu.Core.Rules;
using Dabu.Core.Users;

namespace Dabu.Api.Rules;

public static class RuleEndpoints
{
    private const int MaxTags = 10;
    private const int MaxText = 200;
    private const int PreviewRows = 500;

    public static void MapRuleEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/rules", ListRules);
        app.MapPut("/api/v1/rules/{id:guid}", SaveRule);
        app.MapDelete("/api/v1/rules/{id:guid}", RemoveRule);
        app.MapPut("/api/v1/rules/order", Reorder);
        app.MapPost("/api/v1/rules/preview", Preview);
    }

    private static async Task<IResult> ListRules(HttpContext context, IUserStore users, IRuleStore rules, CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        return Results.Ok((await rules.ListAsync(user.HouseholdId, cancellationToken)).Select(RuleView.From));
    }

    private static async Task<IResult> SaveRule(
        Guid id,
        RuleRequest request,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ICategoryStore categories,
        IRuleStore rules,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var rule = Build(id, user.HouseholdId, request, time.GetUtcNow());
        if (await ProblemAsync(rule, user, accounts, categories, cancellationToken) is { } problem)
        {
            return Results.Problem(problem, statusCode: StatusCodes.Status400BadRequest);
        }

        await rules.SaveAsync(rule, Actors.From(context), cancellationToken);
        var saved = (await rules.ListAsync(user.HouseholdId, cancellationToken)).Single(candidate => candidate.Id == id);
        return Results.Ok(RuleView.From(saved));
    }

    private static async Task<IResult> RemoveRule(Guid id, HttpContext context, IUserStore users, IRuleStore rules, CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        return await rules.RemoveAsync(user.HouseholdId, id, Actors.From(context), cancellationToken) ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> Reorder(RuleOrderRequest request, HttpContext context, IUserStore users, IRuleStore rules, CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var inStage = (await rules.ListAsync(user.HouseholdId, cancellationToken)).Where(rule => rule.Stage == request.Stage).Select(rule => rule.Id).ToHashSet();
        if (!inStage.SetEquals(request.Order) || request.Order.Count != inStage.Count)
        {
            return Results.Problem("Send every rule of that stage, each once.", statusCode: StatusCodes.Status400BadRequest);
        }

        await rules.ReorderAsync(user.HouseholdId, request.Stage, request.Order, Actors.From(context), cancellationToken);
        return Results.Ok((await rules.ListAsync(user.HouseholdId, cancellationToken)).Select(RuleView.From));
    }

    private static async Task<IResult> Preview(
        RuleRequest request,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ICategoryStore categories,
        IImportStore imports,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var rule = Build(Guid.Empty, user.HouseholdId, request, time.GetUtcNow());
        if (await ProblemAsync(rule, user, accounts, categories, cancellationToken) is { } problem)
        {
            return Results.Problem(problem, statusCode: StatusCodes.Status400BadRequest);
        }

        var visible = (await accounts.ListVisibleAsync(user.Id, cancellationToken)).Select(account => account.Id).ToList();
        var pending = await imports.PendingAsync(user.HouseholdId, visible, PreviewRows, cancellationToken);
        var engine = new RuleEngine([rule]);
        var matching = pending.Rows
            .Where(row => engine.Apply(new RuleSubject(row.Payee, row.AccountId, Amount(row))).Applied.Count > 0)
            .ToList();
        return Results.Ok(new RulePreview(matching.Count, pending.Rows.Count, matching.Take(5).Select(row => row.Payee ?? "").ToList()));
    }

    private static decimal Amount(ImportRow row) => row.MinorUnits!.Value / (decimal)Math.Pow(10, Currencies.Find(row.Currency).Exponent);

    private static Rule Build(Guid id, Guid householdId, RuleRequest request, DateTimeOffset now)
    {
        var when = request.When with
        {
            PayeeContains = Blank(request.When.PayeeContains),
            PayeeStartsWith = Blank(request.When.PayeeStartsWith),
            PayeeIs = Blank(request.When.PayeeIs),
            PayeeMatches = Blank(request.When.PayeeMatches),
        };
        var tags = request.Then.AddTags?.Select(tag => tag.Trim()).Where(tag => tag.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var then = request.Then with { SetPayee = Blank(request.Then.SetPayee), AddTags = tags is { Count: > 0 } ? tags : null };
        return new Rule(id, householdId, request.Stage, 0, request.Name.Trim(), when, then, now);
    }

    private static async Task<string?> ProblemAsync(Rule rule, User user, IAccountStore accounts, ICategoryStore categories, CancellationToken cancellationToken)
    {
        string?[] texts = [rule.When.PayeeContains, rule.When.PayeeStartsWith, rule.When.PayeeIs, rule.When.PayeeMatches, rule.Then.SetPayee];
        if (texts.Any(text => text?.Length > MaxText))
        {
            return $"Keep each text under {MaxText} characters.";
        }

        if (rule.Then.AddTags is { } tags && (tags.Count > MaxTags || tags.Any(tag => tag.Length > 40)))
        {
            return $"Use up to {MaxTags} tags of up to 40 characters.";
        }

        if (rule.When.AccountId is { } accountId && (await accounts.ListVisibleAsync(user.Id, cancellationToken)).All(account => account.Id != accountId))
        {
            return "Pick an account of yours.";
        }

        if (rule.Then.SetCategoryId is { } categoryId
            && (await categories.ListAsync(user.HouseholdId, cancellationToken)).All(category => category.Id != categoryId))
        {
            return "Pick one of your categories.";
        }

        return rule.Problem();
    }

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
