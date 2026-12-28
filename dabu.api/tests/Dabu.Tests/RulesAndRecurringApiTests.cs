using System.Net;
using System.Net.Http.Json;
using Dabu.Tests.Support;

namespace Dabu.Tests;

public sealed class RulesAndRecurringApiTests : IAsyncDisposable
{
    private readonly DabuFactory factory = new();

    [Fact]
    public async Task RulesSuggestThePayeeCategoryAndTagsOfWaitingRows()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Kotak savings", null);
        var health = await CategoryAsync(client, "Health");
        await SaveRuleAsync(client, Guid.CreateVersion7(), new
        {
            name = "Pharmacy",
            stage = "Pre",
            when = new { payeeContains = "pharmacy" },
            then = new { setPayee = "Example Pharmacy" },
        });
        await SaveRuleAsync(client, Guid.CreateVersion7(), new
        {
            name = "Medicines",
            stage = "Default",
            when = new { payeeIs = "Example Pharmacy", direction = "Out" },
            then = new { setCategoryId = health, addTags = new[] { "health" } },
        });
        await ImportKotakAsync(client, savings);

        var pharmacy = (await ReviewAsync(client)).Rows.Single(row => row.Payee!.Contains("Pharmacy", StringComparison.Ordinal));

        Assert.Equal(("Example Pharmacy", health), (pharmacy.Suggestion!.Payee, pharmacy.Suggestion.CategoryId));
        Assert.Equal(["health"], pharmacy.Suggestion.Tags);
        Assert.Equal(["Pharmacy", "Medicines"], pharmacy.Suggestion.Rules);
    }

    [Fact]
    public async Task AChoiceMadeInReviewIsSuggestedForTheSameMerchantNextTime()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Kotak savings", null);
        var health = await CategoryAsync(client, "Health");
        await ImportKotakAsync(client, savings);
        var pharmacy = (await ReviewAsync(client)).Rows.Single(row => row.Payee!.Contains("Pharmacy", StringComparison.Ordinal));
        await PostAsync(client, $"/api/v1/review/{pharmacy.Id}/accept", new { entryId = Guid.CreateVersion7(), payee = "Example Pharmacy", categoryId = health });

        await ImportCsvAsync(client, savings, "Date,Description,Amount\n03/05/2026,UPI/Example Pharmacy/610599999999/Medicines,-210.00\n");
        var next = (await ReviewAsync(client)).Rows.Single(row => row.Payee!.Contains("610599999999", StringComparison.Ordinal));

        Assert.Equal(("Example Pharmacy", health, 1), (next.Suggestion!.Payee, next.Suggestion.CategoryId, next.Suggestion.LearnedUses));
        Assert.Empty(next.Suggestion.Rules);
    }

    [Fact]
    public async Task ARuleCanBeTriedOnWaitingRowsAndRulesAreReorderedAsAWhole()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Kotak savings", null);
        await ImportKotakAsync(client, savings);
        var first = Guid.CreateVersion7();
        var second = Guid.CreateVersion7();
        await SaveRuleAsync(client, first, new { name = "UPI", stage = "Default", when = new { payeeStartsWith = "UPI/" }, then = new { addTags = new[] { "upi" } } });
        await SaveRuleAsync(client, second, new { name = "Large", stage = "Default", when = new { amountAtLeast = 10000 }, then = new { addTags = new[] { "large" } } });

        var preview = await (await client.PostAsJsonAsync(
            "/api/v1/rules/preview",
            new { name = "Try", stage = "Default", when = new { payeeStartsWith = "UPI/" }, then = new { addTags = new[] { "upi" } } },
            Requests.Cancellation)).ReadAsync<Preview>();
        var partial = await client.PutAsJsonAsync("/api/v1/rules/order", new { stage = "Default", order = new[] { second } }, Requests.Cancellation);
        var reordered = await (await client.PutAsJsonAsync("/api/v1/rules/order", new { stage = "Default", order = new[] { second, first } }, Requests.Cancellation))
            .ReadAsync<List<RuleView>>();
        var empty = await client.PutAsJsonAsync(
            $"/api/v1/rules/{Guid.CreateVersion7()}",
            new { name = "Nothing", stage = "Default", when = new { }, then = new { setPayee = "x" } },
            Requests.Cancellation);

        Assert.Equal((2, 5), (preview.Matching, preview.Checked));
        Assert.Equal(HttpStatusCode.BadRequest, partial.StatusCode);
        Assert.Equal(["Large", "UPI"], reordered.Select(rule => rule.Name));
        Assert.Contains("at least one condition", await empty.Content.ReadAsStringAsync(Requests.Cancellation));
    }

    [Fact]
    public async Task AMonthlyChargeBecomesARecurringPaymentWithBillsPriceChangesAndRefunds()
    {
        var client = await SignedInAsync();
        var card = await AccountAsync(client, "Card", "0.00");
        var month = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1 - DateTime.UtcNow.Day);
        foreach (var monthsBack in new[] { 3, 2, 1 })
        {
            await EntryAsync(client, card, month.AddMonths(-monthsBack).AddDays(2), "STREAMFLIX.COM", "-649.00");
        }

        var suggestion = (await RecurringAsync(client)).Suggestions.Single();
        var id = Guid.CreateVersion7();
        var saved = await client.PutAsJsonAsync(
            $"/api/v1/recurring/{id}",
            new
            {
                accountId = card,
                name = "Streamflix",
                payeeKey = suggestion.PayeeKey,
                amount = suggestion.Amount.Amount,
                cadence = suggestion.Cadence,
                firstDue = suggestion.NextDue.AddMonths(-3),
                tolerancePercent = suggestion.TolerancePercent,
            },
            Requests.Cancellation);
        await EntryAsync(client, card, month.AddDays(2), "STREAMFLIX.COM", "-699.00");
        await EntryAsync(client, card, month.AddDays(3), "STREAMFLIX.COM", "699.00");

        var page = await RecurringAsync(client);
        var bills = (await client.GetFromJsonAsync<List<Bill>>($"/api/v1/bills?month={month:yyyy-MM}", Requests.Cancellation))!;

        Assert.Equal(("Monthly", 3, "-649.00", 0), (suggestion.Cadence, suggestion.Seen, suggestion.Amount.Amount, suggestion.TolerancePercent));
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Empty(page.Suggestions);
        var bill = Assert.Single(bills);
        Assert.Equal(("Paid", true, "-699.00", "699.00"), (bill.Status, bill.PriceChanged, bill.Paid!.Amount.Amount, bill.Refund!.Amount.Amount));
    }

    [Fact]
    public async Task ADismissedSuggestionStaysAway()
    {
        var client = await SignedInAsync();
        var card = await AccountAsync(client, "Card", "0.00");
        foreach (var date in new[] { "2026-09-05", "2026-10-05", "2026-11-05" })
        {
            await EntryAsync(client, card, DateOnly.Parse(date), "Example Gym", "-1500.00");
        }

        var suggestion = (await RecurringAsync(client)).Suggestions.Single();
        await PostAsync(client, "/api/v1/recurring/dismiss", new { accountId = card, payeeKey = suggestion.PayeeKey }, HttpStatusCode.NoContent);

        Assert.Empty((await RecurringAsync(client)).Suggestions);
    }

    public async ValueTask DisposeAsync() => await factory.DisposeAsync();

    private async Task<HttpClient> SignedInAsync()
    {
        var client = factory.CreateClient();
        await client.CreateFirstAccount();
        return client;
    }

    private static async Task<Guid> AccountAsync(HttpClient client, string name, string? openingBalance)
    {
        var id = Guid.CreateVersion7();
        var response = await client.PostAsJsonAsync(
            "/api/v1/accounts",
            new { id, name, kind = "bank", currency = "INR", openingBalance, openingOn = "2024-01-01" },
            Requests.Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return id;
    }

    private static async Task<Guid> CategoryAsync(HttpClient client, string name)
    {
        var id = Guid.CreateVersion7();
        await PostAsync(client, "/api/v1/categories", new { id, name });
        return id;
    }

    private static async Task EntryAsync(HttpClient client, Guid accountId, DateOnly bookedOn, string payee, string accountChange)
    {
        var categoryChange = accountChange.StartsWith('-') ? accountChange[1..] : $"-{accountChange}";
        await PostAsync(client, "/api/v1/entries", new
        {
            id = Guid.CreateVersion7(),
            bookedOn,
            payee,
            lines = new object[] { new { accountId, amount = accountChange }, new { categoryId = (Guid?)null, amount = categoryChange } },
        });
    }

    private static async Task SaveRuleAsync(HttpClient client, Guid id, object rule)
    {
        var response = await client.PutAsJsonAsync($"/api/v1/rules/{id}", rule, Requests.Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static Task ImportKotakAsync(HttpClient client, Guid accountId) =>
        ImportAsync(client, accountId, File.ReadAllBytes(Path.Combine(FormatFixtures.Folder, "in-kotak-bank-account", "fixtures", "statement.csv")), "in-kotak-bank-account");

    private static Task ImportCsvAsync(HttpClient client, Guid accountId, string csv) =>
        ImportAsync(client, accountId, System.Text.Encoding.UTF8.GetBytes(csv), null);

    private static async Task ImportAsync(HttpClient client, Guid accountId, byte[] content, string? formatId)
    {
        var upload = await client.PostAsync("/api/v1/files?name=statement.csv", new ByteArrayContent(content), Requests.Cancellation);
        var file = await upload.ReadAsync<Uploaded>();
        object request = formatId is null
            ? new { id = Guid.CreateVersion7(), accountId, sha256 = file.Sha256, mapping = file.Guess }
            : new { id = Guid.CreateVersion7(), accountId, sha256 = file.Sha256, formatId };
        await PostAsync(client, "/api/v1/imports", request);
    }

    private static async Task<Review> ReviewAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Review>("/api/v1/review", Requests.Cancellation))!;

    private static async Task<RecurringPage> RecurringAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<RecurringPage>("/api/v1/recurring", Requests.Cancellation))!;

    private static async Task PostAsync(HttpClient client, string path, object body, HttpStatusCode expected = HttpStatusCode.Created)
    {
        var response = await client.PostAsJsonAsync(path, body, Requests.Cancellation);
        Assert.Equal(expected, response.StatusCode);
    }

    private sealed record Uploaded(string Sha256, System.Text.Json.JsonElement? Guess);

    private sealed record Suggestion(string? Payee, Guid? CategoryId, List<string> Tags, List<string> Rules, int? LearnedUses);

    private sealed record Row(Guid Id, string? Payee, Suggestion? Suggestion);

    private sealed record Review(int Waiting, List<Row> Rows);

    private sealed record Preview(int Matching, int Checked);

    private sealed record RuleView(Guid Id, string Name);

    private sealed record Money(string Amount, string Currency);

    private sealed record Candidate(Guid AccountId, string Name, string PayeeKey, Money Amount, string Cadence, DateOnly NextDue, int Seen, int TolerancePercent);

    private sealed record RecurringPage(List<object> Items, List<Candidate> Suggestions);

    private sealed record Charge(Guid EntryId, DateOnly BookedOn, Money Amount);

    private sealed record Bill(string Name, DateOnly DueOn, string Status, Charge? Paid, bool PriceChanged, Charge? Refund);
}
