using Dabu.Core.Recurring;

namespace Dabu.Tests;

public sealed class RecurringTests
{
    private static readonly Guid Savings = Guid.CreateVersion7();
    private static readonly DateOnly Today = new(2026, 12, 20);

    [Fact]
    public void AMonthlyChargeOfTheSameSizeIsSuggested()
    {
        Charge[] charges = [Charge("2026-09-03", -64900, "STREAMFLIX*1234"), Charge("2026-10-03", -64900, "STREAMFLIX*5678"), Charge("2026-11-04", -64900, "STREAMFLIX*9012")];

        var candidate = Assert.Single(RecurringDetector.Detect(charges, new HashSet<(Guid, string)>()));

        Assert.Equal((Cadence.Monthly, new DateOnly(2026, 12, 4), 3, -64900L, 0), (candidate.Cadence, candidate.NextDue, candidate.Seen, candidate.Amount, candidate.TolerancePercent));
        Assert.Equal("streamflix", candidate.PayeeKey);
    }

    [Fact]
    public void OnlyTheSendingSideOfARegularTransferIsSuggested()
    {
        var card = Guid.CreateVersion7();
        var charges = new[] { "2026-09-10", "2026-10-10", "2026-11-10" }
            .SelectMany(date => new[]
            {
                Charge(date, -2_215_200, "Credit card bill") with { Transfer = true },
                new Charge(Guid.CreateVersion7(), card, DateOnly.Parse(date), "Credit card bill", 2_215_200, "INR", Transfer: true),
            })
            .ToList();

        var candidate = Assert.Single(RecurringDetector.Detect(charges, new HashSet<(Guid, string)>()));

        Assert.Equal((Savings, -2_215_200L), (candidate.AccountId, candidate.Amount));
    }

    [Fact]
    public void AFixedPriceThatChangedOnceStillExpectsTheExactPrice()
    {
        Charge[] charges = [Charge("2026-09-03", -64900, "Streamflix"), Charge("2026-10-03", -64900, "Streamflix"), Charge("2026-11-03", -69900, "Streamflix")];

        var candidate = Assert.Single(RecurringDetector.Detect(charges, new HashSet<(Guid, string)>()));

        Assert.Equal((-69900L, 0), (candidate.Amount, candidate.TolerancePercent));
    }

    [Theory]
    [InlineData(new[] { "2026-11-01", "2026-11-08", "2026-11-15" }, new[] { -500L, -520L, -480L }, Cadence.Weekly)]
    [InlineData(new[] { "2024-03-01", "2025-03-02", "2026-03-01" }, new[] { -99900L, -99900L, -99900L }, Cadence.Yearly)]
    public void WeeklyAndYearlyChargesAreRecognised(string[] dates, long[] amounts, Cadence cadence)
    {
        var charges = dates.Zip(amounts, (date, amount) => Charge(date, amount, "Example Gym")).ToList();

        var candidate = Assert.Single(RecurringDetector.Detect(charges, new HashSet<(Guid, string)>()));

        Assert.Equal(cadence, candidate.Cadence);
        Assert.Equal(cadence == Cadence.Weekly ? 14 : 0, candidate.TolerancePercent);
    }

    [Theory]
    [InlineData(new[] { "2026-09-03", "2026-09-20", "2026-11-04" }, new[] { -64900L, -64900L, -64900L })]
    [InlineData(new[] { "2026-09-03", "2026-10-03", "2026-11-03" }, new[] { -64900L, -19900L, -64900L })]
    [InlineData(new[] { "2026-10-03", "2026-11-03" }, new[] { -64900L, -64900L })]
    public void IrregularOrRareChargesAreNotSuggested(string[] dates, long[] amounts)
    {
        var charges = dates.Zip(amounts, (date, amount) => Charge(date, amount, "Example Shop")).ToList();

        Assert.Empty(RecurringDetector.Detect(charges, new HashSet<(Guid, string)>()));
    }

    [Fact]
    public void AChargeAlreadyTrackedOrDismissedIsNotSuggestedAgain()
    {
        Charge[] charges = [Charge("2026-09-03", -64900, "Streamflix"), Charge("2026-10-03", -64900, "Streamflix"), Charge("2026-11-03", -64900, "Streamflix")];

        Assert.Empty(RecurringDetector.Detect(charges, new HashSet<(Guid, string)> { (Savings, "streamflix") }));
    }

    [Fact]
    public void BillsArePaidDueMissedOrUpcoming()
    {
        var rent = Item("Rent", -2_200_000, Cadence.Monthly, "2026-09-05");
        Charge[] charges = [Charge("2026-09-05", -2_200_000, "Rent"), Charge("2026-10-06", -2_200_000, "Rent"), Charge("2026-12-05", -2_200_000, "Rent")];

        var bills = BillCalendar.Between(rent, new DateOnly(2026, 9, 1), new DateOnly(2027, 1, 31), charges, Today);

        Assert.Equal(
            [BillStatus.Paid, BillStatus.Paid, BillStatus.Missed, BillStatus.Paid, BillStatus.Upcoming],
            bills.Select(bill => bill.Status));
        Assert.Equal(BillStatus.Due, BillCalendar.Between(rent, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31), [], new DateOnly(2027, 1, 7)).Single().Status);
    }

    [Fact]
    public void AHigherChargeIsFlaggedAsAPriceChangeAndARefundIsMatched()
    {
        var streaming = Item("Streamflix", -64900, Cadence.Monthly, "2026-10-03");
        Charge[] charges = [Charge("2026-10-03", -64900, "Streamflix"), Charge("2026-11-03", -69900, "Streamflix"), Charge("2026-11-10", 69900, "Streamflix")];

        var bills = BillCalendar.Between(streaming, new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 30), charges, Today);

        Assert.Equal([false, true], bills.Select(bill => bill.PriceChanged));
        Assert.Null(bills[0].Refund);
        Assert.Equal(new DateOnly(2026, 11, 10), bills[1].Refund!.BookedOn);
    }

    private static RecurringItem Item(string name, long amount, Cadence cadence, string firstDue) =>
        new(Guid.CreateVersion7(), Guid.Empty, Savings, name, Dabu.Core.Rules.PayeeKey.Of(name)!, null, amount, "INR", cadence, DateOnly.Parse(firstDue), 0, DateTimeOffset.UnixEpoch);

    private static Charge Charge(string date, long amount, string payee) => new(Guid.CreateVersion7(), Savings, DateOnly.Parse(date), payee, amount, "INR");
}
