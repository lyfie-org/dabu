using Dabu.Core.Audit;
using Dabu.Core.Ledger;
using Dabu.Core.Money;
using Dabu.Core.Users;
using Dabu.Tests.Support;

namespace Dabu.Tests;

public sealed class EntryStoreTests : IAsyncLifetime
{
    private readonly DataServices data = new();
    private readonly IEntryStore entries;
    private readonly User owner;
    private readonly Actor actor;
    private readonly List<Account> accounts = [];
    private readonly List<Guid> categories = [];

    public EntryStoreTests()
    {
        entries = data.Get<IEntryStore>();
        var now = data.Time.GetUtcNow();
        owner = new User(Guid.CreateVersion7(now), Guid.CreateVersion7(now), "asha", "Asha", "hash", UserRole.Admin, now, null);
        actor = new Actor(owner.Id, null);
    }

    public async ValueTask InitializeAsync()
    {
        var now = data.Time.GetUtcNow();
        await data.Get<IUserStore>().TryCreateFirstAsync(owner, "Home", actor, Requests.Cancellation);
        foreach (var (name, currency) in new[] { ("Savings", "INR"), ("Card", "INR"), ("Dollars", "USD") })
        {
            var account = new Account(Guid.CreateVersion7(now), owner.HouseholdId, owner.Id, name, AccountKind.Bank, currency, now, null);
            await data.Get<IAccountStore>().CreateAsync(account, null, actor, Requests.Cancellation);
            accounts.Add(account);
        }

        foreach (var name in new[] { "Food", "Rent", "Travel" })
        {
            var category = new Category(Guid.CreateVersion7(now), owner.HouseholdId, null, name, now);
            await data.Get<ICategoryStore>().TryCreateAsync(category, actor, Requests.Cancellation);
            categories.Add(category.Id);
        }
    }

    [Fact]
    public async Task RunningTotalsMatchAFullRebuildAfterRandomCreatesEditsAndDeletes()
    {
        var random = new Random(31);
        var live = new List<Entry>();
        for (var step = 0; step < 400; step++)
        {
            var action = live.Count == 0 ? 0 : random.Next(4);
            if (action <= 1)
            {
                var entry = RandomEntry(random, Guid.CreateVersion7());
                Assert.Equal(EntryWriteOutcome.Created, await entries.CreateAsync(entry, actor, Requests.Cancellation));
                live.Add(entry);
            }
            else if (action == 2)
            {
                var target = live[random.Next(live.Count)];
                var changed = RandomEntry(random, target.Id);
                Assert.Equal(EntryWriteOutcome.Updated, await entries.UpdateAsync(changed, target.Revision, actor, Requests.Cancellation));
                live[live.IndexOf(target)] = changed with { Revision = target.Revision + 1 };
            }
            else
            {
                var target = live[random.Next(live.Count)];
                Assert.Equal(EntryWriteOutcome.Deleted, await entries.DeleteAsync(owner.HouseholdId, target.Id, target.Revision, actor, Requests.Cancellation));
                live.Remove(target);
            }
        }

        var incremental = await entries.MonthTotalsAsync(owner.HouseholdId, Requests.Cancellation);
        await entries.RebuildMonthTotalsAsync(owner.HouseholdId, Requests.Cancellation);
        var rebuilt = await entries.MonthTotalsAsync(owner.HouseholdId, Requests.Cancellation);

        Assert.NotEmpty(incremental);
        Assert.Equal(rebuilt, incremental);
        Assert.Equal(live.Sum(entry => entry.Postings.Count), incremental.Sum(total => total.Postings));
        Assert.All(
            incremental.GroupBy(total => (total.Currency, total.Month)),
            group => Assert.Equal(0, group.Sum(total => total.MinorUnits)));
    }

    [Fact]
    public async Task AnEditKeepsTheOldVersionAsARevision()
    {
        var entry = RandomEntry(new Random(1), Guid.CreateVersion7());
        await entries.CreateAsync(entry, actor, Requests.Cancellation);

        await entries.UpdateAsync(entry with { Payee = "Corner shop" }, 1, actor, Requests.Cancellation);
        var stored = await entries.FindAsync(owner.HouseholdId, entry.Id, Requests.Cancellation);
        var revisions = await entries.RevisionsAsync(owner.HouseholdId, entry.Id, Requests.Cancellation);

        Assert.Equal(2, stored!.Revision);
        Assert.Equal("Corner shop", stored.Payee);
        var revision = Assert.Single(revisions);
        Assert.Equal(1, revision.Revision);
        Assert.Contains(entry.Payee!, revision.Snapshot);
    }

    [Fact]
    public async Task AnEditBasedOnAnOldRevisionIsRefused()
    {
        var entry = RandomEntry(new Random(2), Guid.CreateVersion7());
        await entries.CreateAsync(entry, actor, Requests.Cancellation);
        await entries.UpdateAsync(entry, 1, actor, Requests.Cancellation);

        var stale = await entries.UpdateAsync(entry with { Memo = "late" }, 1, actor, Requests.Cancellation);

        Assert.Equal(EntryWriteOutcome.Stale, stale);
    }

    [Fact]
    public async Task CreatingTheSameEntryTwiceStoresItOnce()
    {
        var entry = RandomEntry(new Random(3), Guid.CreateVersion7());

        var first = await entries.CreateAsync(entry, actor, Requests.Cancellation);
        var second = await entries.CreateAsync(entry, actor, Requests.Cancellation);
        var totals = await entries.MonthTotalsAsync(owner.HouseholdId, Requests.Cancellation);

        Assert.Equal(EntryWriteOutcome.Created, first);
        Assert.Equal(EntryWriteOutcome.AlreadyExists, second);
        Assert.Equal(entry.Postings.Count, totals.Sum(total => total.Postings));
    }

    [Fact]
    public async Task AccountPagesComeNewestFirstWithoutGapsOrRepeats()
    {
        var random = new Random(4);
        var created = new List<Entry>();
        for (var index = 0; index < 37; index++)
        {
            var entry = index % 4 == 0 ? Expense(accounts[1], random) : Expense(accounts[0], random);
            await entries.CreateAsync(entry, actor, Requests.Cancellation);
            created.Add(entry);
        }

        var seen = new List<Entry>();
        EntryCursor? cursor = null;
        while (true)
        {
            var page = await entries.ListForAccountAsync(accounts[0].Id, EntryFilter.None, cursor, 10, Requests.Cancellation);
            seen.AddRange(page);
            if (page.Count < 10)
            {
                break;
            }

            cursor = new EntryCursor(page[^1].BookedOn, page[^1].Id);
        }

        var expected = created
            .Where(entry => entry.Postings.Any(posting => posting.AccountId == accounts[0].Id))
            .OrderByDescending(entry => entry.BookedOn)
            .ThenByDescending(entry => entry.Id.ToByteArray(bigEndian: true), Comparer<byte[]>.Create((first, second) => first.AsSpan().SequenceCompareTo(second)))
            .Select(entry => entry.Id);
        Assert.Equal(expected, seen.Select(entry => entry.Id));
    }

    public ValueTask DisposeAsync()
    {
        data.Dispose();
        return ValueTask.CompletedTask;
    }

    private Entry RandomEntry(Random random, Guid id)
    {
        var open = accounts.ToDictionary(account => account.Id);
        while (true)
        {
            var source = accounts[random.Next(accounts.Count)];
            var lines = random.Next(4) == 0
                ? TransferLines(random, source)
                : ExpenseLines(random, source);
            var plan = LedgerRules.Plan(lines, open, categories.ToHashSet(), Guid.CreateVersion7);
            if (plan.Error is null)
            {
                var bookedOn = new DateOnly(2026, 1, 1).AddDays(random.Next(365));
                var now = data.Time.GetUtcNow();
                return new Entry(id, owner.HouseholdId, bookedOn, $"Payee {random.Next(50)}", null, 1, owner.Id, now, now, plan.Postings,
                    random.Next(3) == 0 ? ["groceries"] : []);
            }
        }
    }

    private Entry Expense(Account account, Random random)
    {
        var plan = LedgerRules.Plan(ExpenseLines(random, account), accounts.ToDictionary(item => item.Id), categories.ToHashSet(), Guid.CreateVersion7);
        var now = data.Time.GetUtcNow();
        return new Entry(Guid.CreateVersion7(), owner.HouseholdId, new DateOnly(2026, 1, 1).AddDays(random.Next(365)), "Shop", null, 1, owner.Id, now, now, plan.Postings, []);
    }

    private List<EntryLine> ExpenseLines(Random random, Account source)
    {
        var total = random.Next(1, 500000);
        var first = random.Next(1, total + 1);
        var lines = new List<EntryLine> { new(source.Id, null, MinorText(-total), null), new(null, categories[random.Next(categories.Count)], MinorText(first), null) };
        if (total - first > 0)
        {
            lines.Add(new EntryLine(null, random.Next(2) == 0 ? categories[random.Next(categories.Count)] : null, MinorText(total - first), null));
        }

        return lines;
    }

    private List<EntryLine> TransferLines(Random random, Account source)
    {
        var target = accounts.First(account => account.Id != source.Id);
        var amount = random.Next(1, 500000);
        return [new(source.Id, null, MinorText(-amount), null), new(target.Id, null, MinorText(source.Currency == target.Currency ? amount : amount * 83), null)];
    }

    private static string MinorText(long minorUnits) => MinorUnits.Format(minorUnits, Currencies.Find("INR"));
}
