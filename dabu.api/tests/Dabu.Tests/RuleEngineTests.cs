using Dabu.Core.Rules;

namespace Dabu.Tests;

public sealed class RuleEngineTests
{
    private static readonly Guid Savings = Guid.CreateVersion7();
    private static readonly Guid Card = Guid.CreateVersion7();
    private static readonly Guid Groceries = Guid.CreateVersion7();
    private static readonly Guid Treats = Guid.CreateVersion7();

    [Theory]
    [InlineData("UPI/610100001111/Groceries/greenleaf@okexample/EXAMPLE BANK", "groceries greenleaf okexample example")]
    [InlineData("UPI-GREEN LEAF GROCERS-GREENLEAF@OKEXAMPLE-610123456789", "green leaf grocers greenleaf")]
    [InlineData("NEFT CR-EXMP0001234-EXAMPLE TECHNOLOGIES", "exmp example technologies")]
    [InlineData("610123456789", null)]
    [InlineData("  ", null)]
    public void APayeeKeyKeepsTheWordsThatNameTheMerchant(string payee, string? key)
    {
        Assert.Equal(key, PayeeKey.Of(payee));
    }

    [Fact]
    public void LaterStagesSeeEarlierRenamesAndHaveTheLastWord()
    {
        var engine = new RuleEngine([
            Rule(RuleStage.Post, 0, new RuleConditions(PayeeIs: "Green Leaf Grocers", AmountAtMost: 100m), new RuleActions(SetCategoryId: Treats, AddTags: ["small"])),
            Rule(RuleStage.Pre, 0, new RuleConditions(PayeeContains: "green leaf"), new RuleActions(SetPayee: "Green Leaf Grocers")),
            Rule(RuleStage.Default, 0, new RuleConditions(PayeeStartsWith: "green leaf"), new RuleActions(SetCategoryId: Groceries, AddTags: ["food"])),
        ]);

        var large = engine.Apply(new RuleSubject("UPI-GREEN LEAF GROCERS-610123456789", Savings, -1250m));
        var small = engine.Apply(new RuleSubject("UPI-GREEN LEAF GROCERS-610123456790", Savings, -80m));

        Assert.Equal(("Green Leaf Grocers", Groceries, 2), (large.Payee, large.CategoryId, large.Applied.Count));
        Assert.Equal(Treats, small.CategoryId);
        Assert.Equal(["food", "small"], small.Tags);
    }

    [Fact]
    public void WithinAStageRulesRunInTheirOrder()
    {
        var engine = new RuleEngine([
            Rule(RuleStage.Default, 1, new RuleConditions(PayeeContains: "shop"), new RuleActions(SetCategoryId: Treats)),
            Rule(RuleStage.Default, 0, new RuleConditions(PayeeContains: "shop"), new RuleActions(SetCategoryId: Groceries)),
        ]);

        Assert.Equal(Treats, engine.Apply(new RuleSubject("Corner shop", Savings, -10m)).CategoryId);
    }

    [Theory]
    [InlineData("Corner shop", -10, true)]
    [InlineData("Corner shop", 10, false)]
    [InlineData("Corner shop", -600, false)]
    [InlineData("Corner market", -10, false)]
    public void EveryConditionMustHold(string payee, int amount, bool applies)
    {
        var engine = new RuleEngine([
            Rule(RuleStage.Default, 0, new RuleConditions(PayeeMatches: "^corner (shop|store)$", AccountId: Savings, Direction: MoneyDirection.Out, AmountAtMost: 500m), new RuleActions(SetCategoryId: Groceries)),
        ]);

        Assert.Equal(applies, engine.Apply(new RuleSubject(payee, Savings, amount)).Applied.Count == 1);
        Assert.Empty(engine.Apply(new RuleSubject(payee, Card, amount)).Applied);
    }

    [Theory]
    [InlineData("Give the rule at least one condition.")]
    [InlineData("Give the rule at least one thing to do.")]
    [InlineData("The amount range does not make sense.")]
    [InlineData("The payee pattern does not work")]
    public void ARuleThatCannotWorkIsRefusedWithTheReason(string reason)
    {
        Rule rule = reason switch
        {
            "Give the rule at least one condition." => Rule(RuleStage.Default, 0, new RuleConditions(), new RuleActions(SetPayee: "x")),
            "Give the rule at least one thing to do." => Rule(RuleStage.Default, 0, new RuleConditions(PayeeContains: "x"), new RuleActions()),
            "The amount range does not make sense." => Rule(RuleStage.Default, 0, new RuleConditions(AmountAtLeast: 10m, AmountAtMost: 5m), new RuleActions(SetPayee: "x")),
            _ => Rule(RuleStage.Default, 0, new RuleConditions(PayeeMatches: "(unclosed"), new RuleActions(SetPayee: "x")),
        };

        Assert.StartsWith(reason, rule.Problem(), StringComparison.Ordinal);
    }

    private static Rule Rule(RuleStage stage, int position, RuleConditions when, RuleActions then) =>
        new(Guid.CreateVersion7(), Guid.Empty, stage, position, $"{stage} {position}", when, then, DateTimeOffset.UnixEpoch);
}
