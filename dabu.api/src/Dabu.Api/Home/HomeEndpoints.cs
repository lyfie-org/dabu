using System.Security.Claims;
using Dabu.Api.Accounts;
using Dabu.Core.Home;

namespace Dabu.Api.Home;

public static class HomeEndpoints
{
    public static void MapHomeEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/home", async (ClaimsPrincipal principal, IHomeLayoutStore layouts, CancellationToken cancellationToken) =>
            new HomeLayout(await layouts.GetAsync(SessionCookie.RequiredUserId(principal), cancellationToken)));
        app.MapPut("/api/v1/home", SaveLayout);
    }

    private static async Task<IResult> SaveLayout(HomeLayout layout, ClaimsPrincipal principal, IHomeLayoutStore layouts, CancellationToken cancellationToken)
    {
        if (layout.Cards.Distinct().Count() != layout.Cards.Count || !layout.Cards.All(Enum.IsDefined))
        {
            return Results.Problem("List cards Dabu knows, each at most once.", statusCode: StatusCodes.Status400BadRequest);
        }

        await layouts.SaveAsync(SessionCookie.RequiredUserId(principal), layout.Cards, cancellationToken);
        return Results.Ok(layout);
    }

    public sealed record HomeLayout(IReadOnlyList<HomeCard> Cards);
}
