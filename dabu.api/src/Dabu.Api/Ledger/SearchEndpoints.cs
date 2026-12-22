using System.Text.RegularExpressions;
using Dabu.Api.Accounts;
using Dabu.Core.Ledger;
using Dabu.Core.Users;

namespace Dabu.Api.Ledger;

public static partial class SearchEndpoints
{
    private const int MaxTerms = 8;
    private const int DefaultPageSize = 50;
    private const int MaxPageSize = 100;

    public static void MapSearchEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/search", Search);
    }

    public static string? MatchQuery(string? text)
    {
        var terms = Words().Matches(text ?? "").Select(match => $"\"{match.Value}\"*").Take(MaxTerms).ToList();
        return terms.Count == 0 ? null : string.Join(" AND ", terms);
    }

    private static async Task<IResult> Search(
        string? q,
        string? before,
        int? limit,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        IEntryStore entries,
        CancellationToken cancellationToken)
    {
        if (MatchQuery(q) is not { } match)
        {
            return Results.Problem("Type a word or an amount to search for.", statusCode: StatusCodes.Status400BadRequest);
        }

        long? cursor = null;
        if (before is not null)
        {
            if (!long.TryParse(before, out var parsed))
            {
                return Results.Problem("Use the cursor from the previous page.", statusCode: StatusCodes.Status400BadRequest);
            }

            cursor = parsed;
        }

        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var visible = (await accounts.ListVisibleAsync(user.Id, cancellationToken)).Select(account => account.Id).ToList();
        var pageSize = Math.Clamp(limit ?? DefaultPageSize, 1, MaxPageSize);
        var page = await entries.SearchAsync(user.HouseholdId, match, visible, cursor, pageSize, cancellationToken);
        return Results.Ok(new SearchResults(page.Entries.Select(EntryView.From).ToList(), page.Next?.ToString()));
    }

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Words();

    private sealed record SearchResults(IReadOnlyList<EntryView> Entries, string? Next);
}
