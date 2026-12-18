using Dabu.Api.Accounts;
using Dabu.Api.Health;
using Dabu.Api.Hosting;
using Dabu.Core.Users;
using Dabu.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentVariables("DABU_");

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDabuData(DataStartup.ResolveDataDirectory);
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddProblemDetails();
builder.Services.AddValidation();
builder.Services.AddSessionCookie();
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

var app = builder.Build();

try
{
    app.PrepareData();
}
catch (StartupRefusedException exception)
{
    app.Logger.LogCritical("Dabu cannot start: {Reason}", exception.Message);
    return 1;
}

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthEndpoints();
app.MapAccountEndpoints();
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html").AllowAnonymous();

app.Run();
return 0;
