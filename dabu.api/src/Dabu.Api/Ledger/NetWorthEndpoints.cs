using Dabu.Api.Accounts;
using Dabu.Api.Rates;
using Dabu.Core.Ledger;
using Dabu.Core.Money;
using Dabu.Core.Settings;
using Dabu.Core.Users;

namespace Dabu.Api.Ledger;

public static class NetWorthEndpoints
{
    public static void MapNetWorthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/net-worth", GetNetWorth);
    }

    private static async Task<IResult> GetNetWorth(
        string? currency,
        DateOnly? on,
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        IHoldingStore holdings,
        ISettingsStore settings,
        IRateStore rates,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var visible = await accounts.ListVisibleAsync(user.Id, cancellationToken);
        if (await RateEndpoints.ReportCurrencyAsync(currency, user, visible, settings, cancellationToken) is not { } target)
        {
            return Results.Problem($"{currency} is not a currency Dabu knows.", statusCode: StatusCodes.Status400BadRequest);
        }

        var date = on ?? DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var ids = visible.Select(account => account.Id).ToList();
        var report = NetWorth.Calculate(
            visible,
            await accounts.BalancesAsync(ids, cancellationToken),
            await holdings.ListAsync(ids, cancellationToken),
            new RateBook(await rates.LatestAsync(date, cancellationToken)),
            target,
            date);

        return Results.Ok(new NetWorthView(
            report.Currency,
            report.On,
            report.Lines.Select(line => new NetWorthLineView(
                line.Account.Id,
                line.Account.Name,
                line.Account.Kind.ToString().ToLowerInvariant(),
                AmountView.From(line.NativeMinorUnits, line.Account.Currency),
                line.HoldingsMinorUnits == 0 ? null : AmountView.From(line.HoldingsMinorUnits, line.Account.Currency),
                line.Converted is null ? null : AmountView.From(line.Converted.MinorUnits, report.Currency),
                line.Converted?.RateUsed is { } rate ? RateEndpoints.RateView.From(rate) : null)).ToList(),
            AmountView.From(report.Assets, report.Currency),
            AmountView.From(report.Liabilities, report.Currency),
            AmountView.From(report.Total, report.Currency),
            report.MissingRates));
    }

    private sealed record NetWorthLineView(
        Guid AccountId,
        string Name,
        string Kind,
        AmountView Value,
        AmountView? Holdings,
        AmountView? Converted,
        RateEndpoints.RateView? Rate);

    private sealed record NetWorthView(
        string Currency,
        DateOnly On,
        IReadOnlyList<NetWorthLineView> Accounts,
        AmountView Assets,
        AmountView Liabilities,
        AmountView Total,
        IReadOnlyList<string> MissingRates);
}
