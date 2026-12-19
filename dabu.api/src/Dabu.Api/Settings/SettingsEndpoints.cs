using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Dabu.Api.Accounts;
using Dabu.Core.Settings;

namespace Dabu.Api.Settings;

public static class SettingsEndpoints
{
    public static void MapSettingsEndpoints(this IEndpointRouteBuilder app)
    {
        var settings = app.MapGroup("/api/v1/settings");

        settings.MapGet("", (ClaimsPrincipal principal, ISettingsStore store, CancellationToken cancellationToken) =>
            store.GetAsync(SessionCookie.RequiredUserId(principal), cancellationToken));
        settings.MapPut("", SaveSettings);
    }

    private static async Task<IResult> SaveSettings(
        SettingsRequest request,
        HttpContext context,
        ISettingsStore store,
        CancellationToken cancellationToken)
    {
        var settings = new PersonalSettings(
            request.Locale,
            request.BaseCurrency,
            request.DateFormat,
            request.WeekStart,
            request.MonthStartDay,
            request.FinancialYearStartMonth);
        await store.SaveAsync(SessionCookie.RequiredUserId(context.User), settings, Actors.From(context), cancellationToken);
        return Results.Ok(settings);
    }

    public sealed record SettingsRequest(
        [RegularExpression("^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8})*$", ErrorMessage = "Use a language tag such as en-IN.")]
        string? Locale,
        [RegularExpression("^[A-Z]{3}$", ErrorMessage = "Use a three-letter currency code such as INR.")]
        string? BaseCurrency,
        [RegularExpression("^(iso|dmy|mdy)$", ErrorMessage = "Use iso, dmy or mdy.")]
        string? DateFormat,
        [Range(0, 6)]
        int? WeekStart,
        [Range(1, 28)]
        int MonthStartDay,
        [Range(1, 12)]
        int FinancialYearStartMonth);
}
