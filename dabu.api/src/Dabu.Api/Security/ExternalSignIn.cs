using Dabu.Api.Hosting;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Dabu.Api.Security;

public sealed record ExternalSignIn(string? Name)
{
    public const string CookieScheme = "external";
    public const string OidcScheme = "oidc";
    public const string CallbackPath = "/api/v1/session/oidc/callback";

    private const string DefaultName = "single sign-on";

    public bool Configured => Name is not null;

    public static void AddExternalSignIn(IServiceCollection services, IConfiguration configuration)
    {
        var authority = configuration["OIDC_AUTHORITY"];
        if (string.IsNullOrWhiteSpace(authority))
        {
            services.AddSingleton(new ExternalSignIn(Name: null));
            return;
        }

        if (!Uri.TryCreate(authority, UriKind.Absolute, out var authorityUri))
        {
            throw new StartupRefusedException($"DABU_OIDC_AUTHORITY is \"{authority}\", which is not an absolute address.");
        }

        var clientId = configuration["OIDC_CLIENT_ID"];
        if (string.IsNullOrWhiteSpace(clientId))
        {
            throw new StartupRefusedException("DABU_OIDC_AUTHORITY is set but DABU_OIDC_CLIENT_ID is not. Set both to use single sign-on.");
        }

        services.AddSingleton(new ExternalSignIn(configuration["OIDC_NAME"] ?? DefaultName));
        services.AddAuthentication()
            .AddCookie(CookieScheme, options =>
            {
                options.Cookie.Name = "dabu_external";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
            })
            .AddOpenIdConnect(OidcScheme, options =>
            {
                options.Authority = authority;
                options.ClientId = clientId;
                options.ClientSecret = configuration["OIDC_CLIENT_SECRET"];
                options.RequireHttpsMetadata = authorityUri.Scheme == Uri.UriSchemeHttps;
                options.ResponseType = "code";
                options.ResponseMode = "query";
                options.UsePkce = true;
                options.Scope.Clear();
                options.Scope.Add("openid");
                options.MapInboundClaims = false;
                options.SaveTokens = false;
                options.SignInScheme = CookieScheme;
                options.CallbackPath = CallbackPath;
                options.CorrelationCookie.SameSite = SameSiteMode.Lax;
                options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.NonceCookie.SameSite = SameSiteMode.Lax;
                options.NonceCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.Events.OnRemoteFailure = context =>
                {
                    context.HttpContext.RequestServices.GetRequiredService<ILogger<ExternalSignIn>>()
                        .LogWarning(context.Failure, "Single sign-on with {Authority} did not complete", authority);
                    context.Response.Redirect("/?signin=failed");
                    context.HandleResponse();
                    return Task.CompletedTask;
                };
            });
    }
}
