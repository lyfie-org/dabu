using Dabu.Core.Forecasting;
using Dabu.Core.Money;
using Dabu.Core.Recurring;

namespace Dabu.Tests;

public sealed class ForecastTests
{
    private static readonly DateOnly Today = new(2026, 12, 18);

    [Fact]
    public void KnownPaymentsMoveTheBalanceOnTheirDueDateWithinTheirTolerance()
    {
        var report = Project([Bill(-10_000, Today.AddDays(5), 10), Bill(50_000, Today.AddDays(10), 0)], null);

        Assert.Equal((100_000, 100_000, 100_000), Balances(report, 4));
        Assert.Equal((89_000, 90_000, 91_000), Balances(report, 5));
        Assert.Equal((139_000, 140_000, 141_000), Balances(report, 30));
        Assert.Equal((Today.AddDays(5), 90_000), (report.Lowest.On, report.Lowest.Expected));
    }

    [Fact]
    public void AnOverduePaymentIsExpectedTomorrowAndAPaidOneNotAtAll()
    {
        var overdue = Bill(-10_000, Today.AddDays(-2), 0) with { Status = BillStatus.Due };
        var paid = Bill(-30_000, Today.AddDays(2), 0) with { Status = BillStatus.Paid };
        var missed = Bill(-40_000, Today.AddDays(-9), 0) with { Status = BillStatus.Missed };

        var report = Project([overdue, paid, missed], null);

        Assert.Equal((90_000, 90_000, 90_000), Balances(report, 1));
        Assert.Equal((90_000, 90_000, 90_000), Balances(report, 30));
        Assert.Single(report.Payments);
    }

    [Fact]
    public void EverydaySpendingWidensTheRangeDayByDay()
    {
        var report = Project([], Forecast.Everyday([30_000, 60_000, 45_000]));

        Assert.Equal((98_000, 98_500, 99_000), Balances(report, 1));
        Assert.Equal((40_000, 55_000, 70_000), Balances(report, 30));
    }

    [Fact]
    public void WithoutAFullMonthOfHistoryThereIsNoEverydayGuess()
    {
        Assert.Null(Forecast.Everyday([]));
    }

    [Fact]
    public void AnAccountWithoutARateIsLeftOutAndNamed()
    {
        var report = Forecast.Project([("INR", 100_000), ("USD", 5_000)], [], null, new RateBook([]), "INR", Today, 30);

        Assert.Equal(100_000, report.Start);
        Assert.Equal(["USD"], report.MissingRates);
    }

    private static ForecastReport Project(IEnumerable<Bill> bills, EverydaySpending? everyday) =>
        Forecast.Project([("INR", 100_000)], bills, everyday, new RateBook([]), "INR", Today, 30);

    private static (long Low, long Expected, long High) Balances(ForecastReport report, int day) =>
        (report.Points[day].Low, report.Points[day].Expected, report.Points[day].High);

    private static Bill Bill(long amount, DateOnly dueOn, int tolerance)
    {
        var item = new RecurringItem(
            Guid.CreateVersion7(), Guid.Empty, Guid.Empty, "Payment", "payment", null, amount, "INR", Cadence.Monthly, dueOn, tolerance, DateTimeOffset.UnixEpoch);
        return new Bill(item, dueOn, BillStatus.Upcoming, null, false, null);
    }
}
