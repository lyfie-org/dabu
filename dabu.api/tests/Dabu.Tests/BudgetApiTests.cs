using System.Net;
using System.Net.Http.Json;
using Dabu.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Dabu.Tests;

public sealed class BudgetApiTests : IAsyncDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 18);

    private readonly DabuFactory factory = new()
    {
        TestServices = services => services.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 12, 18, 9, 0, 0, TimeSpan.Zero))),
    };

    [Fact]
    public async Task ABudgetFollowsThePersonsOwnMonthAndRollsOver()
    {
        var client = await SignedInAsync(monthStartDay: 10);
        var card = await AccountAsync(client, "Card", "card");
        var food = await CategoryAsync(client, "Food");
        var budget = Guid.CreateVersion7();
        await EntryAsync(client, card, food, "2026-12-09", "Corner shop", "300.00");
        await EntryAsync(client, card, food, "2026-12-10", "Corner shop", "120.50");

        await SaveAsync(client, budget, food, "1000", rollover: true);
        var page = await BudgetsAsync(client);
        var january = await BudgetsAsync(client, "?month=2027-01");
        var november = await BudgetsAsync(client, "?month=2026-11");

        Assert.Equal((new DateOnly(2026, 12, 10), new DateOnly(2027, 1, 9)), (page.From, page.To));
        Assert.Equal(("120.50", "879.50", "0.00"), (page.Budgets[0].Spent.Amount, page.Left.Amount, page.Budgets[0].Carried.Amount));
        Assert.Equal(("879.50", "1879.50"), (january.Budgets[0].Carried.Amount, january.Budgets[0].Left.Amount));
        Assert.Equal(("300.00", "0.00"), (november.Budgets[0].Spent.Amount, november.Budgets[0].Carried.Amount));
    }

    [Fact]
    public async Task TheYearViewUsesTheFinancialYear()
    {
        var client = await SignedInAsync(financialYearStartMonth: 4);
        var card = await AccountAsync(client, "Card", "card");
        var food = await CategoryAsync(client, "Food");
        await EntryAsync(client, card, food, "2026-03-31", "Corner shop", "70.00");
        await EntryAsync(client, card, food, "2026-04-01", "Corner shop", "30.00");
        await SaveAsync(client, Guid.CreateVersion7(), food, "1000");

        var page = await BudgetsAsync(client, "?year=true");

        Assert.Equal((new DateOnly(2026, 4, 1), new DateOnly(2027, 3, 31)), (page.From, page.To));
        Assert.Equal(("12000.00", "30.00"), (page.Available.Amount, page.Spent.Amount));
    }

    [Fact]
    public async Task ACategoryHasOneBudgetAndItsLimitMustBePositive()
    {
        var client = await SignedInAsync();
        var food = await CategoryAsync(client, "Food");
        await SaveAsync(client, Guid.CreateVersion7(), food, "1000");

        await SaveAsync(client, Guid.CreateVersion7(), food, "2000", expected: HttpStatusCode.Conflict);
        await SaveAsync(client, Guid.CreateVersion7(), food, "0", expected: HttpStatusCode.BadRequest);
        await SaveAsync(client, Guid.CreateVersion7(), food, "-5", expected: HttpStatusCode.BadRequest);
        await SaveAsync(client, Guid.CreateVersion7(), Guid.CreateVersion7(), "5", expected: HttpStatusCode.BadRequest);
        var askedForNonsense = await client.GetAsync("/api/v1/budgets?month=soon", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, askedForNonsense.StatusCode);
    }

    [Fact]
    public async Task RemovingAnUnusedCategoryTakesItsBudgetAlong()
    {
        var client = await SignedInAsync();
        var food = await CategoryAsync(client, "Food");
        await SaveAsync(client, Guid.CreateVersion7(), food, "1000");

        var removed = await client.DeleteAsync($"/api/v1/categories/{food}", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Empty((await BudgetsAsync(client)).Budgets);
    }

    [Fact]
    public async Task SpendingFromAnotherPersonsPrivateAccountStaysPrivate()
    {
        var asha = await SignedInAsync();
        var card = await AccountAsync(asha, "Card", "card");
        var food = await CategoryAsync(asha, "Food");
        await EntryAsync(asha, card, food, "2026-12-05", "Secret dinner", "500.00");
        await EntryAsync(asha, card, null, "2026-12-06", "Secret gift", "900.00");
        var ashasBudget = Guid.CreateVersion7();
        await SaveAsync(asha, ashasBudget, food, "1000");
        await asha.CreateMember("ravi");
        var ravi = factory.CreateClient();
        await ravi.SignIn("ravi");
        var cash = await AccountAsync(ravi, "Cash", "cash");
        await EntryAsync(ravi, cash, food, "2026-12-07", "Bakery", "40.00");

        await SaveAsync(ravi, Guid.CreateVersion7(), food, "800");
        await SaveAsync(ravi, ashasBudget, food, "1", expected: HttpStatusCode.Conflict);
        var removedByRavi = await ravi.DeleteAsync($"/api/v1/budgets/{ashasBudget}", Requests.Cancellation);
        var page = await BudgetsAsync(ravi);
        var changes = await ravi.GetFromJsonAsync<Changes>("/api/v1/changes", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, removedByRavi.StatusCode);
        Assert.Equal("40.00", Assert.Single(page.Budgets).Spent.Amount);
        Assert.Equal("40.00", changes!.MoneyOut.Now.Amount);
        Assert.Equal("500.00", Assert.Single((await BudgetsAsync(asha)).Budgets).Spent.Amount);
    }

    [Fact]
    public async Task ChangesCompareTheSameStretchOfLastMonth()
    {
        var client = await SignedInAsync();
        var card = await AccountAsync(client, "Card", "card");
        var food = await CategoryAsync(client, "Food");
        await EntryAsync(client, card, food, "2026-11-18", "Corner shop", "100.00");
        await EntryAsync(client, card, food, "2026-11-19", "Corner shop", "999.00");
        await EntryAsync(client, card, food, "2026-12-02", "Corner shop", "250.00");

        var changes = (await client.GetFromJsonAsync<Changes>("/api/v1/changes", Requests.Cancellation))!;

        Assert.Equal(new DateOnly(2026, 11, 18), changes.BeforeTo);
        Assert.Equal(("100.00", "250.00"), (changes.MoneyOut.Before.Amount, changes.MoneyOut.Now.Amount));
        Assert.Equal(food, Assert.Single(changes.Categories).CategoryId);
    }

    [Fact]
    public async Task TheForecastCountsRegularPaymentsOnceAndIgnoresMovesBetweenOwnAccounts()
    {
        var client = await SignedInAsync();
        var bank = await AccountAsync(client, "Savings", "bank", "100000.00");
        var card = await AccountAsync(client, "Card", "card");
        await AccountAsync(client, "House", "asset", "9000000.00");
        for (var day = Today.AddDays(-91); day < Today; day = day.AddDays(1))
        {
            await EntryAsync(client, bank, null, $"{day:yyyy-MM-dd}", "Corner shop", "10.00");
        }

        foreach (var month in new[] { "2026-10", "2026-11", "2026-12" })
        {
            await EntryAsync(client, bank, null, $"{month}-01", "Landlord", "20000.00");
        }

        await TransferAsync(client, bank, card, "2026-12-15", "Card bill", "500.00");
        await RecurringAsync(client, bank, "Landlord", "-20000.00", "2026-10-01");
        await RecurringAsync(client, bank, "Card bill", "-500.00", "2026-12-15");

        var forecast = (await client.GetFromJsonAsync<ForecastPage>("/api/v1/forecast", Requests.Cancellation))!;
        var tooLong = await client.GetAsync("/api/v1/forecast?days=91", Requests.Cancellation);

        Assert.Equal("39090.00", forecast.Start.Amount);
        Assert.Equal(("300.00", "300.00", 3), (forecast.Everyday!.Low.Amount, forecast.Everyday.High.Amount, forecast.Everyday.Months));
        Assert.Equal(["Card bill"], forecast.OwnTransfers);
        Assert.Equal(("Landlord", new DateOnly(2027, 1, 1)), (Assert.Single(forecast.Payments).Name, forecast.Payments[0].DueOn));
        Assert.Equal((31, "18790.00"), (forecast.Points.Count, forecast.Points[^1].Expected.Amount));
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }

    [Fact]
    public async Task TheHomeScreenRemembersWhichCardsArePinned()
    {
        var client = await SignedInAsync();

        var untouched = await client.GetFromJsonAsync<Home>("/api/v1/home", Requests.Cancellation);
        await client.PutAsJsonAsync("/api/v1/home", new Home(["Budgets", "NetWorth"]), Requests.Cancellation);
        var saved = await client.GetFromJsonAsync<Home>("/api/v1/home", Requests.Cancellation);
        var twice = await client.PutAsJsonAsync("/api/v1/home", new Home(["Budgets", "Budgets"]), Requests.Cancellation);
        var unknown = await client.PutAsJsonAsync("/api/v1/home", new Home(["Weather"]), Requests.Cancellation);

        Assert.Equal(7, untouched!.Cards.Count);
        Assert.Equal(["Budgets", "NetWorth"], saved!.Cards);
        Assert.Equal(HttpStatusCode.BadRequest, twice.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
    }

    public async ValueTask DisposeAsync() => await factory.DisposeAsync();

    private async Task<HttpClient> SignedInAsync(int monthStartDay = 1, int financialYearStartMonth = 1)
    {
        var client = factory.CreateClient();
        await client.CreateFirstAccount();
        await client.PutAsJsonAsync("/api/v1/settings", new { baseCurrency = "INR", monthStartDay, financialYearStartMonth }, Requests.Cancellation);
        return client;
    }

    private static async Task<Guid> AccountAsync(HttpClient client, string name, string kind, string? openingBalance = null)
    {
        var id = Guid.CreateVersion7();
        await PostAsync(client, "/api/v1/accounts", new { id, name, kind, currency = "INR", openingBalance, openingOn = "2024-01-01" });
        return id;
    }

    private static async Task<Guid> CategoryAsync(HttpClient client, string name)
    {
        var id = Guid.CreateVersion7();
        await PostAsync(client, "/api/v1/categories", new { id, name });
        return id;
    }

    private static Task EntryAsync(HttpClient client, Guid accountId, Guid? categoryId, string bookedOn, string payee, string spent) =>
        PostAsync(client, "/api/v1/entries", new
        {
            id = Guid.CreateVersion7(),
            bookedOn,
            payee,
            lines = new object[] { new { accountId, amount = $"-{spent}" }, new { categoryId, amount = spent } },
        });

    private static Task TransferAsync(HttpClient client, Guid from, Guid to, string bookedOn, string payee, string amount) =>
        PostAsync(client, "/api/v1/entries", new
        {
            id = Guid.CreateVersion7(),
            bookedOn,
            payee,
            lines = new object[] { new { accountId = from, amount = $"-{amount}" }, new { accountId = to, amount } },
        });

    private static async Task RecurringAsync(HttpClient client, Guid accountId, string name, string amount, string firstDue)
    {
        var response = await client.PutAsJsonAsync(
            $"/api/v1/recurring/{Guid.CreateVersion7()}",
            new { accountId, name, amount, cadence = "Monthly", firstDue },
            Requests.Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task SaveAsync(
        HttpClient client,
        Guid id,
        Guid categoryId,
        string limit,
        bool rollover = false,
        HttpStatusCode expected = HttpStatusCode.NoContent)
    {
        var response = await client.PutAsJsonAsync($"/api/v1/budgets/{id}", new { categoryId, limit, rollover }, Requests.Cancellation);
        Assert.Equal(expected, response.StatusCode);
    }

    private static async Task<BudgetPage> BudgetsAsync(HttpClient client, string query = "") =>
        (await client.GetFromJsonAsync<BudgetPage>($"/api/v1/budgets{query}", Requests.Cancellation))!;

    private static async Task PostAsync(HttpClient client, string path, object body)
    {
        var response = await client.PostAsJsonAsync(path, body, Requests.Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private sealed record Money(string Amount, string Currency);

    private sealed record BudgetLine(Guid Id, Money Carried, Money Spent, Money Left);

    private sealed record BudgetPage(DateOnly From, DateOnly To, Money Available, Money Spent, Money Left, List<BudgetLine> Budgets);

    private sealed record Change(Money Before, Money Now);

    private sealed record CategoryChange(Guid CategoryId, Change Spent);

    private sealed record Changes(DateOnly BeforeTo, Change MoneyOut, List<CategoryChange> Categories);

    private sealed record Point(DateOnly On, Money Expected);

    private sealed record Payment(string Name, DateOnly DueOn);

    private sealed record Everyday(Money Low, Money High, int Months);

    private sealed record ForecastPage(Money Start, List<Point> Points, List<Payment> Payments, Everyday? Everyday, List<string> OwnTransfers);

    private sealed record Home(List<string> Cards);
}
