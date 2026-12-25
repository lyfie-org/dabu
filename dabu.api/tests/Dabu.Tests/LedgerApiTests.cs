using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dabu.Tests.Support;

namespace Dabu.Tests;

public sealed class LedgerApiTests : IAsyncDisposable
{
    private readonly DabuFactory factory = new();

    [Fact]
    public async Task AnOpeningBalanceShowsAsTheAccountsBalance()
    {
        var client = await SignedInAsync();

        var savings = await CreateAccountAsync(client, "Savings", "INR", "25000.50");

        Assert.Equal([new AmountView("25000.50", "INR")], savings.Balances);
    }

    [Fact]
    public async Task AccountsWithNoEntriesYetAreListed()
    {
        var client = await SignedInAsync();
        await CreateAccountAsync(client, "Savings", "INR", null);

        var account = (await client.GetFromJsonAsync<List<AccountView>>("/api/v1/accounts", Requests.Cancellation))!.Single();

        Assert.Equal(("Savings", 0), (account.Name, account.Balances.Count));
    }

    [Fact]
    public async Task AnExpenseLowersTheBalanceAndIsReadBackWithItsLines()
    {
        var client = await SignedInAsync();
        var savings = await CreateAccountAsync(client, "Savings", "INR", "1000.00");
        var food = await CreateCategoryAsync(client, "Food");

        var created = await PostEntryAsync(client, Expense(savings.Id, food.Id, "450.00", "Corner shop", ["groceries"]));
        var entry = await created.ReadAsync<EntryView>();
        var balance = await BalanceAsync(client, savings.Id);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("\"1\"", created.Headers.ETag!.Tag);
        Assert.Equal(["groceries"], entry.Tags);
        Assert.Equal(2, entry.Lines.Count);
        Assert.Equal(new AmountView("550.00", "INR"), balance);
    }

    [Fact]
    public async Task SendingTheSameNewEntryTwiceRecordsItOnce()
    {
        var client = await SignedInAsync();
        var savings = await CreateAccountAsync(client, "Savings", "INR", "1000.00");
        var food = await CreateCategoryAsync(client, "Food");
        var request = Expense(savings.Id, food.Id, "100.00", "Bakery", []);

        var first = await PostEntryAsync(client, request);
        var second = await PostEntryAsync(client, request);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(new AmountView("900.00", "INR"), await BalanceAsync(client, savings.Id));
    }

    [Fact]
    public async Task UnbalancedEntriesAreRefusedWithAPlainReason()
    {
        var client = await SignedInAsync();
        var savings = await CreateAccountAsync(client, "Savings", "INR", null);
        var food = await CreateCategoryAsync(client, "Food");

        var response = await PostEntryAsync(client, new
        {
            id = Guid.CreateVersion7(),
            bookedOn = "2026-12-01",
            lines = new object[] { new { accountId = savings.Id, amount = "-450.00" }, new { categoryId = food.Id, amount = "400.00" } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("The lines must add up to zero.", (await response.ReadAsync<Problem>()).Detail);
    }

    [Fact]
    public async Task ACrossCurrencyTransferMovesTheSettledAmountsOnBothSides()
    {
        var client = await SignedInAsync();
        var dollars = await CreateAccountAsync(client, "Dollars", "USD", "500.00");
        var rupees = await CreateAccountAsync(client, "Rupees", "INR", null);

        var response = await PostEntryAsync(client, new
        {
            id = Guid.CreateVersion7(),
            bookedOn = "2026-12-01",
            payee = "Remittance",
            lines = new object[] { new { accountId = dollars.Id, amount = "-100.00" }, new { accountId = rupees.Id, amount = "8312.40" } },
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(new AmountView("400.00", "USD"), await BalanceAsync(client, dollars.Id));
        Assert.Equal(new AmountView("8312.40", "INR"), await BalanceAsync(client, rupees.Id));
    }

    [Fact]
    public async Task ChangingAnEntryNeedsItsCurrentRevision()
    {
        var client = await SignedInAsync();
        var savings = await CreateAccountAsync(client, "Savings", "INR", "1000.00");
        var food = await CreateCategoryAsync(client, "Food");
        var request = Expense(savings.Id, food.Id, "100.00", "Bakery", []);
        await PostEntryAsync(client, request);
        var changed = request with { Lines = Expense(savings.Id, food.Id, "250.00", "Bakery", []).Lines };

        var withoutRevision = await client.PutAsJsonAsync($"/api/v1/entries/{request.Id}", changed, Requests.Cancellation);
        var updated = await PutEntryAsync(client, changed, revision: 1);
        var stale = await PutEntryAsync(client, changed, revision: 1);
        var revisions = await client.GetFromJsonAsync<List<RevisionView>>($"/api/v1/entries/{request.Id}/revisions", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.PreconditionRequired, withoutRevision.StatusCode);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal("\"2\"", updated.Headers.ETag!.Tag);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(new AmountView("750.00", "INR"), await BalanceAsync(client, savings.Id));
        Assert.Equal([1], revisions!.Select(revision => revision.Revision));
    }

    [Fact]
    public async Task DeletingAnEntryRestoresTheBalance()
    {
        var client = await SignedInAsync();
        var savings = await CreateAccountAsync(client, "Savings", "INR", "1000.00");
        var food = await CreateCategoryAsync(client, "Food");
        var request = Expense(savings.Id, food.Id, "100.00", "Bakery", []);
        await PostEntryAsync(client, request);

        using var delete = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/entries/{request.Id}");
        delete.Headers.IfMatch.Add(new EntityTagHeaderValue("\"1\""));
        var deleted = await client.SendAsync(delete, Requests.Cancellation);
        var gone = await client.GetAsync($"/api/v1/entries/{request.Id}", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        Assert.Equal(new AmountView("1000.00", "INR"), await BalanceAsync(client, savings.Id));
    }

    [Fact]
    public async Task AccountEntriesArePagedNewestFirst()
    {
        var client = await SignedInAsync();
        var savings = await CreateAccountAsync(client, "Savings", "INR", null);
        var food = await CreateCategoryAsync(client, "Food");
        for (var day = 1; day <= 5; day++)
        {
            await PostEntryAsync(client, Expense(savings.Id, food.Id, "10.00", $"Day {day}", []) with { BookedOn = $"2026-12-0{day}" });
        }

        var first = await client.GetFromJsonAsync<EntryPage>($"/api/v1/accounts/{savings.Id}/entries?limit=3", Requests.Cancellation);
        var second = await client.GetFromJsonAsync<EntryPage>($"/api/v1/accounts/{savings.Id}/entries?limit=3&before={first!.Next}", Requests.Cancellation);

        Assert.Equal(["Day 5", "Day 4", "Day 3"], first.Entries.Select(entry => entry.Payee));
        Assert.Equal(["Day 2", "Day 1"], second!.Entries.Select(entry => entry.Payee));
        Assert.Null(second.Next);
    }

    [Fact]
    public async Task OtherPeopleCannotSeeAnAccountUntilItIsShared()
    {
        var asha = await SignedInAsync();
        await asha.CreateMember("ravi");
        var ravi = factory.CreateClient();
        await ravi.SignIn("ravi");
        var raviId = (await ravi.GetFromJsonAsync<Me>("/api/v1/me", Requests.Cancellation))!.Id;
        var savings = await CreateAccountAsync(asha, "Savings", "INR", "1000.00");
        var food = await CreateCategoryAsync(asha, "Food");
        var request = Expense(savings.Id, food.Id, "100.00", "Bakery", []);
        await PostEntryAsync(asha, request);

        var hiddenAccounts = await ravi.GetFromJsonAsync<List<AccountView>>("/api/v1/accounts", Requests.Cancellation);
        var hiddenEntry = await ravi.GetAsync($"/api/v1/entries/{request.Id}", Requests.Cancellation);
        var hiddenPage = await ravi.GetAsync($"/api/v1/accounts/{savings.Id}/entries", Requests.Cancellation);
        var spending = await PostEntryAsync(ravi, Expense(savings.Id, food.Id, "5.00", "Sneaky", []));

        var shared = await asha.PostAsJsonAsync($"/api/v1/accounts/{savings.Id}/shares", new { userId = raviId }, Requests.Cancellation);
        var visibleAccounts = await ravi.GetFromJsonAsync<List<AccountView>>("/api/v1/accounts", Requests.Cancellation);
        var visibleEntry = await ravi.GetAsync($"/api/v1/entries/{request.Id}", Requests.Cancellation);

        Assert.Empty(hiddenAccounts!);
        Assert.Equal(HttpStatusCode.NotFound, hiddenEntry.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, hiddenPage.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, spending.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, shared.StatusCode);
        Assert.False(Assert.Single(visibleAccounts!).Mine);
        Assert.Equal(HttpStatusCode.OK, visibleEntry.StatusCode);
    }

    [Fact]
    public async Task CategoriesNestAndCannotBeRemovedWhileUsed()
    {
        var client = await SignedInAsync();
        var savings = await CreateAccountAsync(client, "Savings", "INR", "1000.00");
        var food = await CreateCategoryAsync(client, "Food");
        var groceries = await CreateCategoryAsync(client, "Groceries", food.Id);
        await PostEntryAsync(client, Expense(savings.Id, groceries.Id, "10.00", "Shop", []));

        var duplicate = await client.PostAsJsonAsync("/api/v1/categories", new { id = Guid.CreateVersion7(), parentId = food.Id, name = "groceries" }, Requests.Cancellation);
        var removeParent = await client.DeleteAsync($"/api/v1/categories/{food.Id}", Requests.Cancellation);
        var removeUsed = await client.DeleteAsync($"/api/v1/categories/{groceries.Id}", Requests.Cancellation);
        var unused = await CreateCategoryAsync(client, "Gifts");
        var removeUnused = await client.DeleteAsync($"/api/v1/categories/{unused.Id}", Requests.Cancellation);

        Assert.Equal(food.Id, groceries.ParentId);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, removeParent.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, removeUsed.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, removeUnused.StatusCode);
    }

    [Fact]
    public async Task AClosedAccountTakesNoNewEntries()
    {
        var client = await SignedInAsync();
        var savings = await CreateAccountAsync(client, "Savings", "INR", "1000.00");
        var food = await CreateCategoryAsync(client, "Food");

        await client.PutAsJsonAsync($"/api/v1/accounts/{savings.Id}", new { name = "Savings", closed = true }, Requests.Cancellation);
        var response = await PostEntryAsync(client, Expense(savings.Id, food.Id, "10.00", "Shop", []));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task EachPageCarriesTheBalanceAfterItsNewestEntry()
    {
        var client = await SignedInAsync();
        var savings = await CreateAccountAsync(client, "Savings", "INR", "1000.00");
        var food = await CreateCategoryAsync(client, "Food");
        for (var day = 1; day <= 5; day++)
        {
            await PostEntryAsync(client, Expense(savings.Id, food.Id, $"{day}0.00", $"Day {day}", []) with { BookedOn = $"2026-12-0{day}" });
        }

        var first = await client.GetFromJsonAsync<EntryPage>($"/api/v1/accounts/{savings.Id}/entries?limit=2", Requests.Cancellation);
        var second = await client.GetFromJsonAsync<EntryPage>($"/api/v1/accounts/{savings.Id}/entries?limit=2&before={first!.Next}", Requests.Cancellation);

        Assert.Equal(new AmountView("850.00", "INR"), first.BalanceAfterFirst);
        Assert.Equal(new AmountView("940.00", "INR"), second!.BalanceAfterFirst);
    }

    [Fact]
    public async Task ACategoryMovesUnderAnotherButNeverInsideItself()
    {
        var client = await SignedInAsync();
        var food = await CreateCategoryAsync(client, "Food");
        var groceries = await CreateCategoryAsync(client, "Groceries");
        var fruit = await CreateCategoryAsync(client, "Fruit", groceries.Id);

        var moved = await client.PutAsJsonAsync($"/api/v1/categories/{groceries.Id}", new { name = "Groceries", parentId = food.Id }, Requests.Cancellation);
        var loop = await client.PutAsJsonAsync($"/api/v1/categories/{food.Id}", new { name = "Food", parentId = fruit.Id }, Requests.Cancellation);
        var categories = (await client.GetFromJsonAsync<List<CategoryView>>("/api/v1/categories", Requests.Cancellation))!;

        Assert.Equal(HttpStatusCode.NoContent, moved.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, loop.StatusCode);
        Assert.Equal(food.Id, categories.Single(category => category.Id == groceries.Id).ParentId);
        Assert.Null(categories.Single(category => category.Id == food.Id).ParentId);
    }

    [Fact]
    public async Task EveryoneCanListTheActivePeopleInTheirHousehold()
    {
        var asha = await SignedInAsync();
        await asha.CreateMember("ravi");
        var ravi = factory.CreateClient();
        await ravi.SignIn("ravi");

        var people = (await ravi.GetFromJsonAsync<List<Person>>("/api/v1/household", Requests.Cancellation))!;

        Assert.Equal(["Asha", "ravi"], people.Select(person => person.DisplayName).Order());
        Assert.Equal("ravi", people.Single(person => person.You).DisplayName);
    }

    public ValueTask DisposeAsync() => factory.DisposeAsync();

    private async Task<HttpClient> SignedInAsync()
    {
        var client = factory.CreateClient();
        await client.CreateFirstAccount();
        return client;
    }

    private static async Task<AccountView> CreateAccountAsync(HttpClient client, string name, string currency, string? openingBalance)
    {
        var response = await client.PostAsJsonAsync(
            "/api/v1/accounts",
            new { id = Guid.CreateVersion7(), name, kind = "bank", currency, openingBalance, openingOn = "2026-11-30" },
            Requests.Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsync<AccountView>();
    }

    private static async Task<CategoryView> CreateCategoryAsync(HttpClient client, string name, Guid? parentId = null)
    {
        var response = await client.PostAsJsonAsync("/api/v1/categories", new { id = Guid.CreateVersion7(), parentId, name }, Requests.Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsync<CategoryView>();
    }

    private static Task<HttpResponseMessage> PostEntryAsync(HttpClient client, object entry) =>
        client.PostAsJsonAsync("/api/v1/entries", entry, Requests.Cancellation);

    private static Task<HttpResponseMessage> PutEntryAsync(HttpClient client, EntryRequest entry, int revision)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/entries/{entry.Id}") { Content = JsonContent.Create(entry) };
        request.Headers.IfMatch.Add(new EntityTagHeaderValue($"\"{revision}\""));
        return client.SendAsync(request, Requests.Cancellation);
    }

    private static async Task<AmountView> BalanceAsync(HttpClient client, Guid accountId)
    {
        var accounts = await client.GetFromJsonAsync<List<AccountView>>("/api/v1/accounts", Requests.Cancellation);
        return Assert.Single(accounts!.Single(account => account.Id == accountId).Balances);
    }

    private static EntryRequest Expense(Guid accountId, Guid categoryId, string amount, string payee, List<string> tags) =>
        new(Guid.CreateVersion7(), "2026-12-01", payee, [new LineRequest(accountId, null, $"-{amount}"), new LineRequest(null, categoryId, amount)], tags);

    private sealed record EntryRequest(Guid Id, string BookedOn, string Payee, List<LineRequest> Lines, List<string> Tags);

    private sealed record LineRequest(Guid? AccountId, Guid? CategoryId, string Amount);

    private sealed record AccountView(Guid Id, string Name, string Currency, bool Mine, List<AmountView> Balances);

    private sealed record AmountView(string Amount, string Currency);

    private sealed record CategoryView(Guid Id, Guid? ParentId, string Name);

    private sealed record EntryView(Guid Id, string? Payee, int Revision, List<string> Tags, List<object> Lines);

    private sealed record EntryPage(List<EntryView> Entries, string? Next, AmountView? BalanceAfterFirst);

    private sealed record Person(Guid Id, string DisplayName, bool You);

    private sealed record RevisionView(int Revision, string Change);

    private sealed record Problem(string Detail);

    private sealed record Me(Guid Id);
}
