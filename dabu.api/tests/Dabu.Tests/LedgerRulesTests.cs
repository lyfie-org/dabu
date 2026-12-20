using Dabu.Core.Ledger;

namespace Dabu.Tests;

public sealed class LedgerRulesTests
{
    private static readonly Guid Household = Guid.CreateVersion7();
    private static readonly Account Savings = Account("Savings", "INR");
    private static readonly Account Card = Account("Card", "INR");
    private static readonly Account Dollars = Account("Dollars", "USD");
    private static readonly Account Closed = Account("Old", "INR") with { ClosedAt = DateTimeOffset.UnixEpoch };
    private static readonly Guid Food = Guid.CreateVersion7();
    private static readonly Guid Rent = Guid.CreateVersion7();

    private static readonly Dictionary<Guid, Account> Open = new[] { Savings, Card, Dollars }.ToDictionary(account => account.Id);
    private static readonly HashSet<Guid> Categories = [Food, Rent];

    [Fact]
    public void AnExpenseFromOneAccountToOneCategoryBalances()
    {
        var plan = Plan(Line(Savings, "-450.00"), Category(Food, "450.00"));

        Assert.Null(plan.Error);
        Assert.Equal([PostingKind.Account, PostingKind.Category], plan.Postings.Select(posting => posting.Kind));
        Assert.Equal([-45000L, 45000L], plan.Postings.Select(posting => posting.MinorUnits));
        Assert.All(plan.Postings, posting => Assert.Equal("INR", posting.Currency));
    }

    [Fact]
    public void ASplitAcrossCategoriesBalances()
    {
        var plan = Plan(Line(Savings, "-1000"), Category(Food, "300"), Category(Rent, "650"), Uncategorized("50"));

        Assert.Null(plan.Error);
        Assert.Contains(plan.Postings, posting => posting.Kind == PostingKind.Uncategorized && posting.MinorUnits == 5000);
    }

    [Fact]
    public void ATransferBetweenTwoAccountsBalances()
    {
        var plan = Plan(Line(Savings, "-2000"), Line(Card, "2000"));

        Assert.Null(plan.Error);
        Assert.True(LedgerRules.IsBalanced(plan.Postings));
    }

    [Fact]
    public void ACrossCurrencyTransferKeepsBothSettledAmountsAndBalancesThroughAnExchange()
    {
        var plan = Plan(Line(Dollars, "-100.00"), Line(Savings, "8312.40"));

        Assert.Null(plan.Error);
        Assert.Contains(plan.Postings, posting => posting.AccountId == Dollars.Id && posting.MinorUnits == -10000);
        Assert.Contains(plan.Postings, posting => posting.AccountId == Savings.Id && posting.MinorUnits == 831240);
        Assert.Equal(2, plan.Postings.Count(posting => posting.Kind == PostingKind.Exchange));
        Assert.True(LedgerRules.IsBalanced(plan.Postings));
    }

    [Fact]
    public void UnbalancedLinesInOneCurrencyAreRejected()
    {
        Assert.Equal("The lines must add up to zero.", Plan(Line(Savings, "-450"), Category(Food, "400")).Error);
    }

    [Fact]
    public void MoneyCannotLeaveTwoCurrenciesAtOnceWithoutArrivingAnywhere()
    {
        var plan = Plan(Line(Dollars, "-100"), Line(Savings, "-8300"));

        Assert.Equal("A currency exchange needs money leaving in one currency and arriving in another.", plan.Error);
    }

    [Fact]
    public void CategoryLinesNeedACurrencyWhenAccountsDisagree()
    {
        var plan = Plan(Line(Dollars, "-100"), Line(Savings, "8300"), Category(Food, "10"));

        Assert.Equal("Give a currency for each category line when an entry uses several currencies.", plan.Error);
    }

    [Fact]
    public void ClosedUnknownAndForeignAccountsAreRejected()
    {
        Assert.NotNull(Plan(Line(Closed, "-10"), Category(Food, "10")).Error);
        Assert.NotNull(Plan(Line(Account("Someone else's", "INR"), "-10"), Category(Food, "10")).Error);
    }

    [Fact]
    public void AnEntryNeedsAnAccountLine()
    {
        Assert.Equal("An entry needs at least one line on an account.", Plan(Category(Food, "-10"), Category(Rent, "10")).Error);
    }

    [Fact]
    public void AnAccountCannotAppearTwice()
    {
        Assert.Equal("Each account can appear on only one line of an entry.", Plan(Line(Savings, "-10"), Line(Savings, "10")).Error);
    }

    [Fact]
    public void ALineCannotNameBothAnAccountAndACategory()
    {
        var plan = Plan(new EntryLine(Savings.Id, Food, "-10", null), Category(Food, "10"));

        Assert.Equal("A line goes to an account or to a category, not both.", plan.Error);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1.234")]
    [InlineData("abc")]
    public void ZeroAndMalformedAmountsAreRejected(string amount)
    {
        Assert.NotNull(Plan(Line(Savings, amount), Category(Food, "1")).Error);
    }

    [Fact]
    public void AnAccountLineCannotClaimAnotherCurrency()
    {
        var plan = Plan(new EntryLine(Savings.Id, null, "-10", "USD"), Category(Food, "10"));

        Assert.Equal("Savings holds INR, so its line cannot be in USD.", plan.Error);
    }

    [Fact]
    public void EveryAcceptedEntryBalancesInEveryCurrency()
    {
        var random = new Random(20261218);
        var accepted = 0;
        for (var sample = 0; sample < 5000; sample++)
        {
            var plan = LedgerRules.Plan(RandomLines(random), Open, Categories, Guid.CreateVersion7);
            if (plan.Error is not null)
            {
                continue;
            }

            accepted++;
            Assert.True(LedgerRules.IsBalanced(plan.Postings));
            Assert.All(plan.Postings, posting => Assert.NotEqual(0, posting.MinorUnits));
        }

        Assert.True(accepted > 500, $"Only {accepted} random entries were accepted, so the property was barely exercised.");
    }

    private static List<EntryLine> RandomLines(Random random)
    {
        var accounts = Open.Values.OrderBy(_ => random.Next()).Take(random.Next(1, 3)).ToList();
        var lines = accounts.Select(account => new EntryLine(account.Id, null, $"-{random.Next(1, 100000)}", null)).ToList();
        if (accounts.Select(account => account.Currency).Distinct().Count() > 1 && random.Next(2) == 0)
        {
            lines[^1] = lines[^1] with { Amount = lines[^1].Amount.TrimStart('-') };
            return lines;
        }

        var total = -lines.Sum(line => long.Parse(line.Amount));
        var single = accounts.Select(account => account.Currency).Distinct().Count() == 1;
        var parts = random.Next(1, 4);
        for (var part = 0; part < parts && total > 0; part++)
        {
            var share = part == parts - 1 ? total : random.NextInt64(1, total + 1);
            total -= share;
            var currency = single ? null : accounts[0].Currency;
            lines.Add(random.Next(3) == 0
                ? new EntryLine(null, null, share.ToString(), currency)
                : new EntryLine(null, random.Next(2) == 0 ? Food : Rent, share.ToString(), currency));
        }

        return lines;
    }

    private static PostingPlan Plan(params EntryLine[] lines) => LedgerRules.Plan(lines, Open, Categories, Guid.CreateVersion7);

    private static EntryLine Line(Account account, string amount) => new(account.Id, null, amount, null);

    private static EntryLine Category(Guid category, string amount) => new(null, category, amount, null);

    private static EntryLine Uncategorized(string amount) => new(null, null, amount, null);

    private static Account Account(string name, string currency) =>
        new(Guid.CreateVersion7(), Household, Guid.CreateVersion7(), name, AccountKind.Bank, currency, DateTimeOffset.UnixEpoch, null);
}
