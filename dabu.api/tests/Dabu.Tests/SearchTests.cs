using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dabu.Api.Ledger;
using Dabu.Core.Ledger;
using Dabu.Data;
using Dabu.Tests.Support;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Dabu.Tests;

public sealed class SearchTests : IAsyncDisposable
{
    private readonly DabuFactory factory = new();

    [Theory]
    [InlineData("swig", true)]
    [InlineData("SWIGGY dinner", true)]
    [InlineData("biryani", true)]
    [InlineData("450", true)]
    [InlineData("takeaway", true)]
    [InlineData("zomato", false)]
    public async Task SearchFindsPayeesNotesTagsAndAmountsByPrefix(string query, bool found)
    {
        var (client, savings, food) = await SetUpAsync();
        await PostAsync(client, savings, food, "2026-12-01", "Swiggy dinner", "450.00", memo: "biryani", tags: ["takeaway"]);

        var results = await SearchAsync(client, query);

        Assert.Equal(found, results.Entries.Count == 1);
    }

    [Fact]
    public async Task ResultsComeNewestFirstAcrossPages()
    {
        var (client, savings, food) = await SetUpAsync();
        foreach (var day in new[] { 3, 1, 5, 2, 4 })
        {
            await PostAsync(client, savings, food, $"2026-12-0{day}", $"Tea day {day}", "10.00");
        }

        var first = await SearchAsync(client, "tea", limit: 3);
        var second = await SearchAsync(client, "tea", limit: 3, before: first.Next);

        Assert.Equal(["Tea day 5", "Tea day 4", "Tea day 3"], first.Entries.Select(entry => entry.Payee));
        Assert.Equal(["Tea day 2", "Tea day 1"], second.Entries.Select(entry => entry.Payee));
        Assert.Null(second.Next);
    }

    [Fact]
    public async Task EditsAndDeletionsKeepTheIndexTrue()
    {
        var (client, savings, food) = await SetUpAsync();
        var id = await PostAsync(client, savings, food, "2026-12-01", "Old name", "10.00");

        await ChangePayeeAsync(client, id, savings, food, "New name");
        var oldNameAfterEdit = await SearchAsync(client, "old");
        var newNameAfterEdit = await SearchAsync(client, "new");
        using var delete = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/entries/{id}");
        delete.Headers.IfMatch.Add(new EntityTagHeaderValue("\"2\""));
        await client.SendAsync(delete, Requests.Cancellation);
        var afterDelete = await SearchAsync(client, "new");

        Assert.Empty(oldNameAfterEdit.Entries);
        Assert.Single(newNameAfterEdit.Entries);
        Assert.Empty(afterDelete.Entries);
    }

    [Fact]
    public async Task PeopleOnlyFindEntriesInAccountsTheyCanSee()
    {
        var (asha, savings, food) = await SetUpAsync();
        await asha.CreateMember("ravi");
        var ravi = factory.CreateClient();
        await ravi.SignIn("ravi");
        await PostAsync(asha, savings, food, "2026-12-01", "Private shopping", "99.00");

        var results = await SearchAsync(ravi, "private");

        Assert.Empty(results.Entries);
    }

    [Fact]
    public async Task AnEmptySearchIsRefused()
    {
        var (client, _, _) = await SetUpAsync();

        var response = await client.GetAsync("/api/v1/search?q=%20%2B%2B", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task EntriesWrittenBeforeTheIndexExistedAreIndexedAtStartup()
    {
        var (client, savings, food) = await SetUpAsync();
        await PostAsync(client, savings, food, "2026-12-01", "Bakery", "10.00");
        await using (var connection = new SqliteConnection($"Data Source={new DataDirectory(factory.DataRoot).DatabaseFile}"))
        {
            await connection.OpenAsync(Requests.Cancellation);
            await using var forget = connection.CreateCommand();
            forget.CommandText = "delete from entry_search; update entry set search_rowid = null;";
            await forget.ExecuteNonQueryAsync(Requests.Cancellation);
        }

        var indexed = await factory.Services.GetRequiredService<IEntryStore>().IndexUnsearchableAsync(Requests.Cancellation);
        var results = await SearchAsync(client, "bakery");

        Assert.Equal(2, indexed);
        Assert.Single(results.Entries);
    }

    [Theory]
    [InlineData("tea coffee", "\"tea\"* AND \"coffee\"*")]
    [InlineData("\"; drop", "\"drop\"*")]
    [InlineData("Café 4,50", "\"Café\"* AND \"4\"* AND \"50\"*")]
    [InlineData("  ", null)]
    public void TypedTextBecomesSafePrefixTerms(string typed, string? expected)
    {
        Assert.Equal(expected, SearchEndpoints.MatchQuery(typed));
    }

    [Fact]
    public async Task LedgerFiltersNarrowByDateAndCategoryIncludingSubcategories()
    {
        var (client, savings, food) = await SetUpAsync();
        var groceries = await CategoryAsync(client, "Groceries", food);
        var rent = await CategoryAsync(client, "Rent", null);
        await PostAsync(client, savings, food, "2026-11-30", "Restaurant", "50.00");
        await PostAsync(client, savings, groceries, "2026-12-02", "Market", "20.00");
        await PostAsync(client, savings, rent, "2026-12-03", "Landlord", "900.00");
        await PostAsync(client, savings, null, "2026-12-04", "Mystery", "5.00");

        var foodInDecember = await PageAsync(client, savings, $"from=2026-12-01&category={food}");
        var uncategorized = await PageAsync(client, savings, "category=uncategorized");
        var unfiltered = await PageAsync(client, savings, "");

        Assert.Equal(["Market"], foodInDecember.Entries.Select(entry => entry.Payee));
        Assert.Null(foodInDecember.BalanceAfterFirst);
        Assert.Equal(["Mystery"], uncategorized.Entries.Select(entry => entry.Payee));
        Assert.NotNull(unfiltered.BalanceAfterFirst);
    }

    public ValueTask DisposeAsync() => factory.DisposeAsync();

    private async Task<(HttpClient Client, Guid Savings, Guid Food)> SetUpAsync()
    {
        var client = factory.CreateClient();
        await client.CreateFirstAccount();
        var savings = Guid.CreateVersion7();
        await client.PostAsJsonAsync("/api/v1/accounts", new { id = savings, name = "Savings", kind = "bank", currency = "INR", openingBalance = "10000.00" }, Requests.Cancellation);
        return (client, savings, await CategoryAsync(client, "Food", null));
    }

    private static async Task<Guid> CategoryAsync(HttpClient client, string name, Guid? parentId)
    {
        var id = Guid.CreateVersion7();
        await client.PostAsJsonAsync("/api/v1/categories", new { id, name, parentId }, Requests.Cancellation);
        return id;
    }

    private static async Task<Guid> PostAsync(
        HttpClient client,
        Guid account,
        Guid? category,
        string bookedOn,
        string payee,
        string amount,
        string? memo = null,
        string[]? tags = null)
    {
        var id = Guid.CreateVersion7();
        var response = await client.PostAsJsonAsync("/api/v1/entries", Entry(id, account, category, bookedOn, payee, amount, memo, tags), Requests.Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return id;
    }

    private static async Task ChangePayeeAsync(HttpClient client, Guid id, Guid account, Guid category, string payee)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/entries/{id}")
        {
            Content = JsonContent.Create(Entry(id, account, category, "2026-12-01", payee, "10.00", null, null)),
        };
        request.Headers.IfMatch.Add(new EntityTagHeaderValue("\"1\""));
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(request, Requests.Cancellation)).StatusCode);
    }

    private static object Entry(Guid id, Guid account, Guid? category, string bookedOn, string payee, string amount, string? memo, string[]? tags) => new
    {
        id,
        bookedOn,
        payee,
        memo,
        tags = tags ?? [],
        lines = new object[]
        {
            new { accountId = account, amount = $"-{amount}" },
            category is null ? new { amount } : new { categoryId = category, amount },
        },
    };

    private static async Task<Results> SearchAsync(HttpClient client, string query, int limit = 50, string? before = null)
    {
        var address = $"/api/v1/search?q={Uri.EscapeDataString(query)}&limit={limit}{(before is null ? "" : $"&before={before}")}";
        return (await client.GetFromJsonAsync<Results>(address, Requests.Cancellation))!;
    }

    private static async Task<Page> PageAsync(HttpClient client, Guid account, string query) =>
        (await client.GetFromJsonAsync<Page>($"/api/v1/accounts/{account}/entries?{query}", Requests.Cancellation))!;

    private sealed record Found(Guid Id, string? Payee);

    private sealed record Results(List<Found> Entries, string? Next);

    private sealed record Page(List<Found> Entries, object? BalanceAfterFirst);
}
