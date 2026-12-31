using Dabu.Api.Ledger;
using Dabu.Core.Forecasting;
using Dabu.Core.Recurring;

namespace Dabu.Api.Forecasting;

public sealed record ForecastPointView(DateOnly On, AmountView Low, AmountView Expected, AmountView High)
{
    public static ForecastPointView From(ForecastPoint point, string currency) =>
        new(
            point.On,
            AmountView.From(point.Low, currency),
            AmountView.From(point.Expected, currency),
            AmountView.From(point.High, currency));
}

public sealed record ExpectedPaymentView(Guid ItemId, string Name, Guid AccountId, DateOnly DueOn, AmountView Amount, AmountView Low, AmountView High)
{
    public static ExpectedPaymentView From(ExpectedPayment payment)
    {
        var item = payment.Bill.Item;
        return new ExpectedPaymentView(
            item.Id,
            item.Name,
            item.AccountId,
            payment.Bill.DueOn,
            AmountView.From(item.Amount, item.Currency),
            AmountView.From(payment.Low, item.Currency),
            AmountView.From(payment.High, item.Currency));
    }
}

public sealed record EverydayView(AmountView Low, AmountView Typical, AmountView High, int Months)
{
    public static EverydayView From(EverydaySpending everyday, string currency) =>
        new(
            AmountView.From(everyday.Low, currency),
            AmountView.From(everyday.Typical, currency),
            AmountView.From(everyday.High, currency),
            everyday.Windows);
}

public sealed record ForecastView(
    AmountView Start,
    IReadOnlyList<ForecastPointView> Points,
    ForecastPointView Lowest,
    IReadOnlyList<ExpectedPaymentView> Payments,
    EverydayView? Everyday,
    IReadOnlyList<string> OwnTransfers,
    IReadOnlyList<string> MissingRates)
{
    public static ForecastView From(ForecastReport report, IEnumerable<RecurringItem> ownTransfers) =>
        new(
            AmountView.From(report.Start, report.Currency),
            report.Points.Select(point => ForecastPointView.From(point, report.Currency)).ToList(),
            ForecastPointView.From(report.Lowest, report.Currency),
            report.Payments.Select(ExpectedPaymentView.From).ToList(),
            report.Everyday is null ? null : EverydayView.From(report.Everyday, report.Currency),
            ownTransfers.Select(item => item.Name).ToList(),
            report.MissingRates);
}
