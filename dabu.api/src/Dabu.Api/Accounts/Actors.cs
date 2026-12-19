using Dabu.Core.Audit;
using Dabu.Data;

namespace Dabu.Api.Accounts;

public static class Actors
{
    public static Actor From(HttpContext context) =>
        new(SessionCookie.UserId(context.User), AddressOf(context));

    public static string? AddressOf(HttpContext context) => ClientAddress.Of(context);
}
