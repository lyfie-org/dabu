using Dabu.Core.Budgets;
using Dabu.Core.Ledger;
using Dabu.Core.Money;

namespace Dabu.Tests;

public sealed class BudgetCalculatorTests
{
    private static readonly Guid Owner = Guid.CreateVersion7();
    private static readonly Category Food = new(Guid.CreateVersion7(), Owner, null, "Food", DateTimeOffset.UnixEpoch);
    private static readonly Category Groceries = new(Guid.CreateVersion7(), Owner, Food.Id, "Groceries", DateTimeOffset.UnixEpoch);
    private static readonly Category Rent = new(Guid.CreateVersion7(), Owner, null, "Rent", DateTimeOffset.UnixEpoch);

    [Theory]
    [InlineData("2026-12-24", 25, "2026-11-25", "2026-12-24")]
    [InlineData("2026-12-25", 25, "2026-12-25", "2027-01-24")]
    [InlineData("2026-01-03", 6, "2025-12-06", "2026-01-05")]
    [InlineData("2028-02-29", 1, "2028-02-01", "2028-02-29")]
    [InlineData("2026-03-27", 28, "2026-02-28", "2026-03-27")]
    public void AMonthStartsOnTheChosenDay(string day, int startDay, string start, string end)
    {
        var period = MonthPeriod.Containing(DateOnly.Parse(day), startDay);

        Assert.Equal((DateOnly.Parse(start), DateOnly.Parse(end)), (period.Start, period.End));
    }

    [Theory]
    [InlineData(2027, 2, "2026-04-06", "2027-04-05")]
    [InlineData(2027, 4, "2027-04-06", "2028-04-05")]
    public void AFinancialYearCoversTwelveMonthsFromItsFirst(int year, int month, string start, string end)
    {
        var periods = new MonthPeriod(year, month, 6).FinancialYear(4);

        Assert.Equal(12, periods.Count);
        Assert.Equal((DateOnly.Parse(start), DateOnly.Parse(end)), (periods[0].Start, periods[^1].End));
    }

    [Fact]
    public void SubcategoriesCountTowardsTheirParentOnceInTheTotal()
    {
        var report = Calculate(
            [Budgeted(Food, 10_000), Budgeted(Groceries, 6_000), Budgeted(Rent, 45_000)],
            [Spent(Food, 202612, 1_000), Spent(Groceries, 202612, 2_500), Spent(Rent, 202612, 45_000)],
            [new MonthPeriod(2026, 12, 1)]);

        Assert.Equal([3_500, 2_500, 45_000], report.Budgets.Select(status => status.Spent));
        Assert.Equal((55_000, 48_500), (report.Available, report.Spent));
    }

    [Fact]
    public void WhatIsLeftAndWhatWasOverspentRollOver()
    {
        var budget = Budgeted(Food, 10_000) with { RolloverFrom = 202610 };

        var report = Calculate(
            [budget],
            [Spent(Food, 202609, 50_000), Spent(Food, 202610, 4_000), Spent(Groceries, 202611, 13_000), Spent(Food, 202612, 1_000)],
            [new MonthPeriod(2026, 12, 1)]);

        var status = Assert.Single(report.Budgets);
        Assert.Equal((3_000, 13_000, 12_000), (status.Carried, status.Available, status.Left));
    }

    [Fact]
    public void ANewLimitLeavesEarlierMonthsAlone()
    {
        var budget = Budgeted(Food, 10_000) with { RolloverFrom = 202611, Limits = [new(202611, 10_000), new(202612, 20_000)] };

        var november = Calculate([budget], [], [new MonthPeriod(2026, 11, 1)]).Budgets[0];
        var december = Calculate([budget], [], [new MonthPeriod(2026, 12, 1)]).Budgets[0];
        var september = Calculate([budget], [], [new MonthPeriod(2026, 9, 1)]).Budgets[0];

        Assert.Equal((10_000, 0), (november.Limit, november.Carried));
        Assert.Equal((20_000, 10_000), (december.Limit, december.Carried));
        Assert.Equal((10_000, 0), (september.Limit, september.Carried));
    }

    [Fact]
    public void AYearAddsUpItsMonthlyLimits()
    {
        var report = Calculate(
            [Budgeted(Food, 10_000)],
            [Spent(Food, 202604, 9_000), Spent(Food, 202703, 2_000)],
            new MonthPeriod(2026, 12, 1).FinancialYear(4));

        Assert.Equal((120_000, 11_000), (report.Available, report.Spent));
    }

    [Fact]
    public void SpendingWithoutARateIsLeftOutAndNamed()
    {
        var report = Calculate(
            [Budgeted(Food, 10_000)],
            [Spent(Food, 202612, 1_000), Spent(Food, 202612, 500) with { Currency = "USD" }],
            [new MonthPeriod(2026, 12, 1)]);

        Assert.Equal(1_000, report.Spent);
        Assert.Equal(["USD"], report.MissingRates);
    }

    [Fact]
    public void ChangesSeparateMoneyInFromMoneyOutAndNameTheBiggestMoves()
    {
        SpendingTotal[] before = [Spent(Food, 202611, 4_000), Spent(Rent, 202611, 45_000), Loose(202611, 500), Loose(202611, -200)];
        SpendingTotal[] now = [Spent(Food, 202612, 9_000), Spent(Groceries, 202612, -100), Spent(Rent, 202612, 45_000)];

        var changes = SpendingChanges.Compare(before, now, new RateBook([]), "INR", new DateOnly(2026, 12, 24));

        Assert.Equal(new AmountChange(200, 100), changes.MoneyIn);
        Assert.Equal(new AmountChange(49_500, 54_000), changes.MoneyOut);
        Assert.Equal(new CategoryChange(Food.Id, new AmountChange(4_000, 9_000)), Assert.Single(changes.Categories));
    }

    private static BudgetReport Calculate(IReadOnlyList<Budget> budgets, IReadOnlyList<SpendingTotal> spending, IReadOnlyList<MonthPeriod> periods)
    {
        var noRates = spending.Select(total => total.Month).Append(periods[^1].Key).Distinct().ToDictionary(month => month, _ => new RateBook([]));
        return BudgetCalculator.Calculate(budgets, [Food, Groceries, Rent], spending, noRates, periods, "INR");
    }

    private static Budget Budgeted(Category category, long limit) =>
        new(Guid.CreateVersion7(), Owner, category.Id, "INR", null, DateTimeOffset.UnixEpoch, [new BudgetLimit(202612, limit)]);

    private static SpendingTotal Spent(Category category, int month, long minorUnits) => new(category.Id, month, "INR", minorUnits);

    private static SpendingTotal Loose(int month, long minorUnits) => new(null, month, "INR", minorUnits);
}
