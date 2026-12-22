using System.ComponentModel.DataAnnotations;
using Dabu.Api.Accounts;
using Dabu.Core.Ledger;
using Dabu.Core.Money;
using Dabu.Core.Settings;
using Dabu.Core.Users;

namespace Dabu.Api.Rates;

public static class RateEndpoints
{
    public static void MapRateEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/rates", ListRates);
        app.MapPost("/api/v1/rates", SaveManualRate);
        app.MapDelete("/api/v1/rates/manual", RemoveManualRate);
    }

    public static async Task<string?> ReportCurrencyAsync(
        string? requested,
        User user,
        IReadOnlyList<Account> visible,
        ISettingsStore settings,
        CancellationToken cancellationToken)
    {
        if (requested is not null)
        {
            return Currencies.TryFind(requested, out _) ? requested : null;
        }

        var preferred = (await settings.GetAsync(user.Id, cancellationToken)).BaseCurrency;
        return preferred
            ?? visible.GroupBy(account => account.Currency).OrderByDescending(group => group.Count()).Select(group => group.Key).FirstOrDefault()
            ?? "INR";
    }

    private static async Task<IResult> ListRates(
        string? to,
        DateOnly? on,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ISettingsStore settings,
        IRateStore rates,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var visible = await accounts.ListVisibleAsync(user.Id, cancellationToken);
        if (await ReportCurrencyAsync(to, user, visible, settings, cancellationToken) is not { } target)
        {
            return Results.Problem($"{to} is not a currency Dabu knows.", statusCode: StatusCodes.Status400BadRequest);
        }

        var date = on ?? DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var book = new RateBook(await rates.LatestAsync(date, cancellationToken));
        var inUse = visible.Select(account => account.Currency).Where(currency => currency != target).Distinct().Order(StringComparer.Ordinal);
        var manual = await rates.ManualAsync(cancellationToken);

        return Results.Ok(new RatesView(
            target,
            date,
            inUse.Select(currency => new CurrencyRateView(currency, book.Find(currency, target, date) is { } rate ? RateView.From(rate) : null)).ToList(),
            manual.Select(RateView.From).ToList()));
    }

    private static async Task<IResult> SaveManualRate(
        ManualRateRequest request,
        HttpContext context,
        IRateStore rates,
        CancellationToken cancellationToken)
    {
        if (!Currencies.TryFind(request.Base, out _) || !Currencies.TryFind(request.Quote, out _) || request.Base == request.Quote)
        {
            return Results.Problem("Use two different currencies that Dabu knows.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (!FixedPoint.TryParse(request.Rate, FixedPoint.RateScale, out var scaled) || scaled == 0)
        {
            return Results.Problem(
                $"Enter the rate as a positive number with up to {FixedPoint.RateScale} decimal places.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var rate = new ExchangeRate(request.Base, request.Quote, request.On, FixedPoint.ToDecimal(scaled, FixedPoint.RateScale), RateSource.Manual);
        await rates.SaveManualAsync(rate, Actors.From(context), cancellationToken);
        return Results.Ok(RateView.From(rate));
    }

    private static async Task<IResult> RemoveManualRate(
        string @base,
        string quote,
        DateOnly on,
        HttpContext context,
        IRateStore rates,
        CancellationToken cancellationToken) =>
        await rates.RemoveManualAsync(@base, quote, on, Actors.From(context), cancellationToken) ? Results.NoContent() : Results.NotFound();

    public sealed record ManualRateRequest(
        [Required, RegularExpression("^[A-Z]{3}$")] string Base,
        [Required, RegularExpression("^[A-Z]{3}$")] string Quote,
        DateOnly On,
        [Required, StringLength(32)] string Rate);

    public sealed record RateView(string Base, string Quote, DateOnly On, string Rate, string Source)
    {
        public static RateView From(ExchangeRate rate) =>
            new(
                rate.Base,
                rate.Quote,
                rate.On,
                FixedPoint.Format(FixedPoint.FromDecimal(rate.Rate, FixedPoint.RateScale), FixedPoint.RateScale),
                rate.Source.ToString().ToLowerInvariant());
    }

    private sealed record CurrencyRateView(string Currency, RateView? Rate);

    private sealed record RatesView(string To, DateOnly On, IReadOnlyList<CurrencyRateView> Currencies, IReadOnlyList<RateView> Manual);
}
