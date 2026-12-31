using Dabu.Api.Accounts;
using Dabu.Api.Budgets;
using Dabu.Api.Forecasting;
using Dabu.Api.Health;
using Dabu.Api.Home;
using Dabu.Api.Hosting;
using Dabu.Api.Imports;
using Dabu.Api.Jobs;
using Dabu.Api.Ledger;
using Dabu.Api.Mail;
using Dabu.Api.Rates;
using Dabu.Api.Recurring;
using Dabu.Api.Rules;
using Dabu.Api.Security;
using Dabu.Api.Settings;
using Dabu.Api.Statements;
using Dabu.Api.Updates;
using Dabu.Core.Imports.Formats;
using Dabu.Core.Jobs;
using Dabu.Core.Mail;
using Dabu.Core.Statements;
using Dabu.Core.Users;
using Dabu.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentVariables("DABU_");

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(FormatLibrary.Shipped);
builder.Services.AddSingleton<LedgerCheck>();
builder.Services.AddDabuData(DataStartup.ResolveDataDirectory);
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddSingleton<PasswordConfirmation>();
builder.Services.AddProblemDetails();
builder.Services.AddValidation();
builder.Services.AddSessionCookie();
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
    .AddPolicy(SessionCookie.AdminPolicy, policy => policy.RequireRole("admin"));

builder.Services.AddHttpClient<UpdateChecker>();
builder.Services.AddSingleton<JobRunner>();
builder.Services.AddTransient<IJobHandler, HousekeepingJob>();
builder.Services.AddTransient<IJobHandler, UpdateCheckJob>();
builder.Services.AddHttpClient<RateFetcher>();
builder.Services.AddTransient<IJobHandler>(provider => provider.GetRequiredService<RateFetcher>());
builder.Services.AddSingleton<IMailbox, MailKitMailbox>();
builder.Services.AddSingleton<AlertIntake>();
builder.Services.AddSingleton<MailChecker>();
builder.Services.AddTransient<IJobHandler, MailPollJob>();
builder.Services.AddHostedService<JobWorker>();

try
{
    builder.Services.AddTrustedProxies(builder.Configuration);
    ExternalSignIn.AddExternalSignIn(builder.Services, builder.Configuration);
    builder.Services.AddSingleton(RateSourceSettings.From(builder.Configuration));
}
catch (StartupRefusedException exception)
{
    Console.Error.WriteLine($"Dabu cannot start: {exception.Message}");
    return 1;
}

var app = builder.Build();

try
{
    await app.PrepareDataAsync();
}
catch (StartupRefusedException exception)
{
    app.Logger.LogCritical("Dabu cannot start: {Reason}", exception.Message);
    return 1;
}

app.UseForwardedHeaders();
app.UseSecurityHeaders();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthEndpoints();
app.MapAccountEndpoints();
app.MapSessionEndpoints();
app.MapUserEndpoints();
app.MapSettingsEndpoints();
app.MapUpdateEndpoints();
app.MapSecurityEndpoints();
app.MapTwoFactorEndpoints();
app.MapPasskeyEndpoints();
app.MapExternalSignInEndpoints();
app.MapLedgerAccountEndpoints();
app.MapCategoryEndpoints();
app.MapEntryEndpoints();
app.MapSearchEndpoints();
app.MapRateEndpoints();
app.MapNetWorthEndpoints();
app.MapHoldingEndpoints();
app.MapImportEndpoints();
app.MapReviewEndpoints();
app.MapSourceEndpoints();
app.MapStatementEndpoints();
app.MapMailEndpoints();
app.MapRuleEndpoints();
app.MapRecurringEndpoints();
app.MapBudgetEndpoints();
app.MapForecastEndpoints();
app.MapHomeEndpoints();
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html").AllowAnonymous();

app.Run();
return 0;
