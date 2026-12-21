using Dabu.Core.Users;
using Microsoft.AspNetCore.Identity;

namespace Dabu.Api.Accounts;

public static class UserEndpoints
{
    public static void MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/household", ListActiveMembers);

        var users = app.MapGroup("/api/v1/users").RequireAuthorization(SessionCookie.AdminPolicy);

        users.MapGet("", ListHousehold);
        users.MapPost("", CreateMember);
        users.MapPost("/{id:guid}/disable", (Guid id, HttpContext context, IUserStore store, CancellationToken cancellationToken) =>
            SetDisabled(id, true, context, store, cancellationToken));
        users.MapPost("/{id:guid}/enable", (Guid id, HttpContext context, IUserStore store, CancellationToken cancellationToken) =>
            SetDisabled(id, false, context, store, cancellationToken));
    }

    private static async Task<IEnumerable<HouseholdPerson>> ListActiveMembers(HttpContext context, IUserStore users, CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var members = await users.ListHouseholdAsync(user.HouseholdId, cancellationToken);
        return members
            .Where(member => member.DisabledAt is null)
            .Select(member => new HouseholdPerson(member.Id, member.DisplayName, member.Id == user.Id));
    }

    private static async Task<IEnumerable<HouseholdMember>> ListHousehold(HttpContext context, IUserStore users, CancellationToken cancellationToken)
    {
        var admin = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var members = await users.ListHouseholdAsync(admin.HouseholdId, cancellationToken);
        return members.Select(HouseholdMember.From);
    }

    private static async Task<IResult> CreateMember(
        NewUserRequest request,
        HttpContext context,
        IUserStore users,
        IPasswordHasher<User> hasher,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var admin = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var now = time.GetUtcNow();
        var member = new User(Guid.CreateVersion7(now), admin.HouseholdId, request.UserName, request.DisplayName.Trim(), "", UserRole.Member, now, null);
        member = member with { PasswordHash = hasher.HashPassword(member, request.Password) };

        if (!await users.TryCreateMemberAsync(member, Actors.From(context), cancellationToken))
        {
            return Results.Problem("That username is already taken.", statusCode: StatusCodes.Status409Conflict);
        }

        return Results.Created($"/api/v1/users/{member.Id}", HouseholdMember.From(member));
    }

    private static async Task<IResult> SetDisabled(Guid id, bool disabled, HttpContext context, IUserStore users, CancellationToken cancellationToken)
    {
        var admin = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        if (id == admin.Id)
        {
            return Results.Problem("You cannot disable your own account.", statusCode: StatusCodes.Status400BadRequest);
        }

        var target = await users.FindByIdAsync(id, cancellationToken);
        if (target is null || target.HouseholdId != admin.HouseholdId)
        {
            return Results.NotFound();
        }

        await users.SetDisabledAsync(id, disabled, Actors.From(context), cancellationToken);
        return Results.NoContent();
    }
}
