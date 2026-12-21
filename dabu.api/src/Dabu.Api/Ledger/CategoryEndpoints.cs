using Dabu.Api.Accounts;
using Dabu.Core.Ledger;
using Dabu.Core.Users;

namespace Dabu.Api.Ledger;

public static class CategoryEndpoints
{
    public static void MapCategoryEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/categories", ListCategories);
        app.MapPost("/api/v1/categories", CreateCategory);
        app.MapPut("/api/v1/categories/{id:guid}", ChangeCategory);
        app.MapDelete("/api/v1/categories/{id:guid}", RemoveCategory);
    }

    private static async Task<IEnumerable<CategoryView>> ListCategories(
        HttpContext context,
        IUserStore users,
        ICategoryStore categories,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        return (await categories.ListAsync(user.HouseholdId, cancellationToken)).Select(CategoryView.From);
    }

    private static async Task<IResult> CreateCategory(
        NewCategoryRequest request,
        HttpContext context,
        IUserStore users,
        ICategoryStore categories,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var existing = await categories.ListAsync(user.HouseholdId, cancellationToken);
        if (existing.FirstOrDefault(category => category.Id == request.Id) is { } same)
        {
            return Results.Ok(CategoryView.From(same));
        }

        if (request.ParentId is { } parentId && existing.All(category => category.Id != parentId))
        {
            return Results.Problem("The parent category does not exist.", statusCode: StatusCodes.Status400BadRequest);
        }

        var category = new Category(request.Id, user.HouseholdId, request.ParentId, request.Name.Trim(), time.GetUtcNow());
        if (!await categories.TryCreateAsync(category, Actors.From(context), cancellationToken))
        {
            return Results.Problem("A category with that name already exists here.", statusCode: StatusCodes.Status409Conflict);
        }

        return Results.Created($"/api/v1/categories/{category.Id}", CategoryView.From(category));
    }

    private static async Task<IResult> ChangeCategory(
        Guid id,
        CategoryChangeRequest request,
        HttpContext context,
        IUserStore users,
        ICategoryStore categories,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var existing = (await categories.ListAsync(user.HouseholdId, cancellationToken)).ToDictionary(category => category.Id);
        if (!existing.ContainsKey(id))
        {
            return Results.NotFound();
        }

        if (request.ParentId is { } parentId && (!existing.ContainsKey(parentId) || IsWithin(parentId, id, existing)))
        {
            return Results.Problem("A category cannot move inside itself or a category that does not exist.", statusCode: StatusCodes.Status400BadRequest);
        }

        return await categories.TryUpdateAsync(user.HouseholdId, id, request.Name.Trim(), request.ParentId, Actors.From(context), cancellationToken)
            ? Results.NoContent()
            : Results.Problem("A category with that name already exists there.", statusCode: StatusCodes.Status409Conflict);
    }

    private static bool IsWithin(Guid candidate, Guid ancestor, IReadOnlyDictionary<Guid, Category> categories)
    {
        for (Guid? current = candidate; current is { } id; current = categories[id].ParentId)
        {
            if (id == ancestor)
            {
                return true;
            }
        }

        return false;
    }

    private static async Task<IResult> RemoveCategory(
        Guid id,
        HttpContext context,
        IUserStore users,
        ICategoryStore categories,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        return await categories.RemoveAsync(user.HouseholdId, id, Actors.From(context), cancellationToken) switch
        {
            CategoryRemoval.Removed => Results.NoContent(),
            CategoryRemoval.InUse => Results.Problem(
                "This category still has entries or subcategories. Move them first.",
                statusCode: StatusCodes.Status409Conflict),
            _ => Results.NotFound(),
        };
    }
}
