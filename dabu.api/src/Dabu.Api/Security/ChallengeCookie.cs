namespace Dabu.Api.Security;

public sealed record ChallengeCookie(string Name, string Path, SameSiteMode SameSite)
{
    public static readonly ChallengeCookie SignIn = new("dabu_challenge", "/api/v1/session", SameSiteMode.Strict);
    public static readonly ChallengeCookie Security = new("dabu_challenge", "/api/v1/security", SameSiteMode.Strict);
    public static readonly ChallengeCookie ExternalLink = new("dabu_link", "/api/v1/session/oidc", SameSiteMode.Lax);

    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    public void Set(HttpContext context, string token) =>
        context.Response.Cookies.Append(Name, token, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSite,
            Secure = context.Request.IsHttps,
            Path = Path,
            MaxAge = Lifetime,
        });

    public string? Read(HttpContext context) => context.Request.Cookies[Name];

    public void Clear(HttpContext context) => context.Response.Cookies.Delete(Name, new CookieOptions { Path = Path });
}
