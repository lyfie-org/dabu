using Dabu.Core.Users;

namespace Dabu.Api.Accounts;

public static class CurrentUsers
{
    public static async Task<User> RequireAsync(HttpContext context, IUserStore users, CancellationToken cancellationToken) =>
        await users.FindByIdAsync(SessionCookie.RequiredUserId(context.User), cancellationToken)
            ?? throw new InvalidOperationException("The signed-in user no longer exists.");
}
