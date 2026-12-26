using System.Net;
using System.Net.Http.Json;
using Dabu.Tests.Support;

namespace Dabu.Tests;

public sealed class ReconciliationApiTests : IAsyncDisposable
{
    private readonly DabuFactory factory = new();

    [Fact]
    public async Task AClosingBalanceThatMatchesTheLedgerReconcilesTheAccount()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Savings", "1000.00", "2026-11-30");
        await ExpenseAsync(client, savings, "2026-12-02", "200.00");
        await ExpenseAsync(client, savings, "2026-12-05", "50.00");

        var reconciliation = await AddStatementAsync(client, savings, "2026-12-03", "800.00");

        Assert.Equal(new DateOnly(2026, 12, 3), reconciliation.MatchesThrough);
        Assert.True(reconciliation.Latest!.Matches);
        Assert.Equal("800.00", reconciliation.Latest.Ledger.Amount);
        Assert.Equal(1, reconciliation.Unverified);
    }

    [Fact]
    public async Task AClosingBalanceThatDiffersSaysByHowMuch()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Savings", "1000.00", "2026-11-30");
        await AddStatementAsync(client, savings, "2026-11-30", "1000.00");
        await ExpenseAsync(client, savings, "2026-12-02", "200.00");

        var reconciliation = await AddStatementAsync(client, savings, "2026-12-03", "550.00");

        Assert.False(reconciliation.Latest!.Matches);
        Assert.Equal("-250.00", reconciliation.Latest.Difference.Amount);
        Assert.Equal(new DateOnly(2026, 11, 30), reconciliation.MatchesThrough);
        Assert.Equal(1, reconciliation.Unverified);
    }

    [Fact]
    public async Task AnImportedStatementMatchesOnceEveryRowIsReviewed()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Kotak savings", "20000.00", "2026-03-31");
        var batch = await ImportKotakAsync(client, savings);

        var before = await ReconciliationAsync(client, savings);
        foreach (var row in (await ReviewAsync(client)).Rows)
        {
            await AcceptAsync(client, row.Id);
        }

        var after = await ReconciliationAsync(client, savings);
        var detail = await client.GetFromJsonAsync<BatchDetail>($"/api/v1/imports/{batch}", Requests.Cancellation);

        Assert.Equal((false, 5, "42601.50"), (before.Latest!.Matches, before.WaitingForReview, before.Latest.Difference.Amount));
        Assert.Equal((true, 0, 0), (after.Latest!.Matches, after.WaitingForReview, after.Unverified));
        Assert.Equal(new DateOnly(2026, 4, 21), after.MatchesThrough);
        Assert.Equal("0.00", after.Latest.OpeningDifference!.Amount);
        Assert.Equal(("20000.00", "62601.50"), (detail!.Statement!.Opening!.Amount, detail.Statement.Closing.Amount));
    }

    [Fact]
    public async Task ASkippedRowLeavesTheStatementOutByItsAmount()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Kotak savings", "20000.00", "2026-03-31");
        await ImportKotakAsync(client, savings);
        var rows = (await ReviewAsync(client)).Rows;
        foreach (var row in rows.Where(row => row.Payee != "MB:SENT TO EXAMPLE SAVINGS ACCOUNT"))
        {
            await AcceptAsync(client, row.Id);
        }

        var skipped = rows.Single(row => row.Payee == "MB:SENT TO EXAMPLE SAVINGS ACCOUNT");
        await client.PostAsync($"/api/v1/review/{skipped.Id}/skip", null, Requests.Cancellation);

        var reconciliation = await ReconciliationAsync(client, savings);

        Assert.False(reconciliation.Latest!.Matches);
        Assert.Equal("-25000.00", reconciliation.Latest.Difference.Amount);
        Assert.Null(reconciliation.MatchesThrough);
        Assert.Equal(0, reconciliation.WaitingForReview);
    }

    [Fact]
    public async Task AMissingOpeningBalanceShowsAsAnOpeningDifference()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Kotak savings", null, null);
        await ImportKotakAsync(client, savings);
        foreach (var row in (await ReviewAsync(client)).Rows)
        {
            await AcceptAsync(client, row.Id);
        }

        var latest = (await ReconciliationAsync(client, savings)).Latest!;

        Assert.Equal(("20000.00", "20000.00"), (latest.OpeningDifference!.Amount, latest.Difference.Amount));
    }

    [Fact]
    public async Task OnlyClosingBalancesEnteredByHandCanBeRemoved()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Kotak savings", "20000.00", "2026-03-31");
        var batch = await ImportKotakAsync(client, savings);
        var manual = (await AddStatementAsync(client, savings, "2026-03-31", "20000.00")).Statements.Single(statement => statement.BatchId is null);
        var imported = (await ReconciliationAsync(client, savings)).Statements.Single(statement => statement.BatchId == batch);

        var removeImported = await client.DeleteAsync($"/api/v1/statements/{imported.Id}", Requests.Cancellation);
        var removeManual = await client.DeleteAsync($"/api/v1/statements/{manual.Id}", Requests.Cancellation);
        await client.DeleteAsync($"/api/v1/imports/{batch}", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.Conflict, removeImported.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, removeManual.StatusCode);
        Assert.Empty((await ReconciliationAsync(client, savings)).Statements);
    }

    [Fact]
    public async Task EveryOpenAccountIsSummarisedAndAFutureStatementIsRefused()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Savings", "1000.00", "2026-11-30");
        await AccountAsync(client, "Cash", null, null);
        await AddStatementAsync(client, savings, "2026-11-30", "1000.00");

        var summaries = await client.GetFromJsonAsync<List<Reconciliation>>("/api/v1/reconciliation", Requests.Cancellation);
        var future = await client.PostAsJsonAsync(
            $"/api/v1/accounts/{savings}/statements",
            new { id = Guid.CreateVersion7(), on = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)), closing = "1000.00" },
            Requests.Cancellation);

        Assert.Equal(2, summaries!.Count);
        Assert.Equal(new DateOnly(2026, 11, 30), summaries.Single(summary => summary.AccountId == savings).MatchesThrough);
        Assert.Equal(HttpStatusCode.BadRequest, future.StatusCode);
    }

    [Fact]
    public async Task OthersInTheHouseholdCannotSeeOrChangeAnUnsharedAccountsStatements()
    {
        var asha = await SignedInAsync();
        await asha.CreateMember("ravi");
        var ravi = factory.CreateClient();
        await ravi.SignIn("ravi");
        var savings = await AccountAsync(asha, "Savings", "1000.00", "2026-11-30");
        var statement = (await AddStatementAsync(asha, savings, "2026-11-30", "1000.00")).Statements.Single();

        var read = await ravi.GetAsync($"/api/v1/accounts/{savings}/reconciliation", Requests.Cancellation);
        var add = await ravi.PostAsJsonAsync(
            $"/api/v1/accounts/{savings}/statements",
            new { id = Guid.CreateVersion7(), on = "2026-11-30", closing = "1.00" },
            Requests.Cancellation);
        var remove = await ravi.DeleteAsync($"/api/v1/statements/{statement.Id}", Requests.Cancellation);
        var summaries = await ravi.GetFromJsonAsync<List<Reconciliation>>("/api/v1/reconciliation", Requests.Cancellation);

        Assert.Equal(
            (HttpStatusCode.NotFound, HttpStatusCode.NotFound, HttpStatusCode.NotFound),
            (read.StatusCode, add.StatusCode, remove.StatusCode));
        Assert.Empty(summaries!);
    }

    public async ValueTask DisposeAsync() => await factory.DisposeAsync();

    private async Task<HttpClient> SignedInAsync()
    {
        var client = factory.CreateClient();
        await client.CreateFirstAccount();
        return client;
    }

    private static async Task<Guid> AccountAsync(HttpClient client, string name, string? openingBalance, string? openingOn)
    {
        var id = Guid.CreateVersion7();
        var response = await client.PostAsJsonAsync(
            "/api/v1/accounts",
            new { id, name, kind = "bank", currency = "INR", openingBalance, openingOn },
            Requests.Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return id;
    }

    private static async Task ExpenseAsync(HttpClient client, Guid accountId, string bookedOn, string amount)
    {
        var response = await client.PostAsJsonAsync(
            "/api/v1/entries",
            new
            {
                id = Guid.CreateVersion7(),
                bookedOn,
                payee = "Shop",
                lines = new object[]
                {
                    new { accountId, amount = $"-{amount}" },
                    new { categoryId = (Guid?)null, amount },
                },
            },
            Requests.Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private static async Task<Reconciliation> AddStatementAsync(HttpClient client, Guid accountId, string on, string closing)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/v1/accounts/{accountId}/statements",
            new { id = Guid.CreateVersion7(), on, closing },
            Requests.Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsync<Reconciliation>();
    }

    private static async Task<Reconciliation> ReconciliationAsync(HttpClient client, Guid accountId) =>
        (await client.GetFromJsonAsync<Reconciliation>($"/api/v1/accounts/{accountId}/reconciliation", Requests.Cancellation))!;

    private static async Task<Guid> ImportKotakAsync(HttpClient client, Guid accountId)
    {
        var kotak = await File.ReadAllBytesAsync(Path.Combine(FormatFixtures.Folder, "in-kotak-bank-account", "fixtures", "statement.csv"), Requests.Cancellation);
        var upload = await client.PostAsync("/api/v1/files?name=kotak.csv", new ByteArrayContent(kotak), Requests.Cancellation);
        var file = await upload.ReadAsync<Uploaded>();
        var response = await client.PostAsJsonAsync(
            "/api/v1/imports",
            new { id = Guid.CreateVersion7(), accountId, sha256 = file.Sha256, formatId = "in-kotak-bank-account" },
            Requests.Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadAsync<Batch>()).Id;
    }

    private static async Task<Review> ReviewAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Review>("/api/v1/review", Requests.Cancellation))!;

    private static async Task AcceptAsync(HttpClient client, Guid rowId)
    {
        var response = await client.PostAsJsonAsync($"/api/v1/review/{rowId}/accept", new { entryId = Guid.CreateVersion7() }, Requests.Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private sealed record Money(string Amount, string Currency);

    private sealed record Check(Guid Id, Guid? BatchId, Money Ledger, Money Difference, Money? OpeningDifference, bool Matches);

    private sealed record Reconciliation(Guid AccountId, DateOnly? MatchesThrough, Check? Latest, int Unverified, int WaitingForReview, List<Check> Statements);

    private sealed record Uploaded(string Sha256);

    private sealed record Batch(Guid Id);

    private sealed record Period(Money? Opening, Money Closing);

    private sealed record BatchDetail(Period? Statement);

    private sealed record Row(Guid Id, string? Payee);

    private sealed record Review(int Waiting, List<Row> Rows);
}
