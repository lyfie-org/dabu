using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Dabu.Tests.Support;

namespace Dabu.Tests;

public sealed class ImportApiTests : IAsyncDisposable
{
    private const string Statement =
        """
        Example Bank statement
        Txn Date,Narration,Ref No,Withdrawal,Deposit,Balance
        01/12/2026,UPI GROCER,R1,450.00,,9550.00
        02/12/2026,SALARY DEC,R2,,90000.00,99550.00
        03/12/2026,RENT DEC,R3,25000.00,,74550.00
        31/02/2026,BROKEN ROW,R4,10.00,,74540.00
        """;

    private readonly DabuFactory factory = new();

    [Fact]
    public async Task UploadingShowsAPreviewAndAGuessAndKeepsTheOriginal()
    {
        var client = await SignedInAsync();

        var file = await UploadAsync(client, Statement);
        var original = await client.GetByteArrayAsync($"/api/v1/files/{file.Sha256}", Requests.Cancellation);

        Assert.Equal("csv", file.Format);
        Assert.Equal(6, file.RowCount);
        Assert.Equal(2, file.Guess!.Value.GetProperty("headerRows").GetInt32());
        Assert.Equal(3, file.Guess.Value.GetProperty("debitColumn").GetInt32());
        Assert.Equal(Statement, Encoding.UTF8.GetString(original));
    }

    [Fact]
    public async Task ImportingTheSameFileAgainCreatesNothing()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Savings", "INR");
        var file = await UploadAsync(client, Statement);
        var first = await ImportAsync(client, savings, file);
        var waiting = await ReviewAsync(client);
        await AcceptAsync(client, waiting.Rows[0].Id, null);
        await PostAsync(client, $"/api/v1/review/{waiting.Rows[1].Id}/skip", null, HttpStatusCode.NoContent);

        var second = await ImportAsync(client, savings, await UploadAsync(client, Statement));
        var after = await ReviewAsync(client);

        Assert.Equal((4, 3, 0, 1), (first.Read, first.Added, first.Duplicates, first.Unreadable));
        Assert.Equal((4, 0, 3, 1), (second.Read, second.Added, second.Duplicates, second.Unreadable));
        Assert.Equal(1, after.Waiting);
        Assert.Equal("RENT DEC", after.Rows.Single().Payee);
    }

    [Fact]
    public async Task AnOverlappingExportAddsOnlyTheNewRows()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Savings", "INR");
        await ImportAsync(client, savings, await UploadAsync(client, Statement));
        var later = Statement.Replace("31/02/2026,BROKEN ROW,R4,10.00,,74540.00", "04/12/2026,ELECTRICITY,R5,1800.00,,72750.00");

        var batch = await ImportAsync(client, savings, await UploadAsync(client, later));

        Assert.Equal((1, 3), (batch.Added, batch.Duplicates));
    }

    [Fact]
    public async Task ADeletedImportedEntryDoesNotComeBack()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Savings", "INR");
        await ImportAsync(client, savings, await UploadAsync(client, Statement));
        var row = (await ReviewAsync(client)).Rows[0];
        var entry = await AcceptAsync(client, row.Id, null);
        var deleteRequest = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/entries/{entry.Id}");
        deleteRequest.Headers.IfMatch.Add(new("\"1\""));
        var deleted = await client.SendAsync(deleteRequest, Requests.Cancellation);

        var again = await ImportAsync(client, savings, await UploadAsync(client, Statement));

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(0, again.Added);
    }

    [Fact]
    public async Task DiscardingAnImportLetsTheFileComeInAgain()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Savings", "INR");
        var batch = await ImportAsync(client, savings, await UploadAsync(client, Statement));

        var discarded = await client.DeleteAsync($"/api/v1/imports/{batch.Id}", Requests.Cancellation);
        var gone = await client.GetAsync($"/api/v1/imports/{batch.Id}", Requests.Cancellation);
        var again = await ImportAsync(client, savings, await UploadAsync(client, Statement));

        Assert.Equal(HttpStatusCode.NoContent, discarded.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        Assert.Equal(3, again.Added);
    }

    [Fact]
    public async Task UnreadableRowsAreListedWithTheirReason()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Savings", "INR");
        var batch = await ImportAsync(client, savings, await UploadAsync(client, Statement));

        var detail = await client.GetFromJsonAsync<BatchDetail>($"/api/v1/imports/{batch.Id}", Requests.Cancellation);

        var problem = detail!.Problems.Single();
        Assert.Equal(6, problem.LineNumber);
        Assert.Equal("\"31/02/2026\" is not a date in day-month-year order.", problem.Problem);
        Assert.Equal("BROKEN ROW", problem.Cells[1]);
    }

    [Fact]
    public async Task AnAcceptedRowShowsWhereItCameFrom()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Savings", "INR");
        var food = await CategoryAsync(client, "Groceries");
        var batch = await ImportAsync(client, savings, await UploadAsync(client, Statement));
        var row = (await ReviewAsync(client)).Rows.Single(item => item.Payee == "UPI GROCER");

        var entry = await AcceptAsync(client, row.Id, new { entryId = Guid.CreateVersion7(), categoryId = food, payee = "Grocer" });
        var sources = await client.GetFromJsonAsync<List<Source>>($"/api/v1/entries/{entry.Id}/sources", Requests.Cancellation);
        var accountSources = await client.GetFromJsonAsync<AccountSources>($"/api/v1/accounts/{savings}/sources", Requests.Cancellation);

        Assert.Equal("Grocer", entry.Payee);
        Assert.Equal(new DateOnly(2026, 12, 1), entry.BookedOn);
        Assert.Contains(entry.Lines, line => line.CategoryId == food && line.Amount == "450.00");
        var source = sources!.Single();
        Assert.Equal((batch.Id, "statement.csv", 3, "mapped-table/1"), (source.BatchId, source.FileName, source.LineNumber, source.Parser));
        Assert.Equal(["01/12/2026", "UPI GROCER", "R1", "450.00", "", "9550.00"], source.Cells);
        Assert.Equal("Txn Date", source.Header[0]);
        Assert.Equal((1, 0), (accountSources!.Imported, accountSources.ByHand));
    }

    [Fact]
    public async Task ASplitMustAddUpToTheRow()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Savings", "INR");
        var rent = await CategoryAsync(client, "Rent");
        var power = await CategoryAsync(client, "Power");
        await ImportAsync(client, savings, await UploadAsync(client, Statement));
        var row = (await ReviewAsync(client)).Rows.Single(item => item.Payee == "RENT DEC");

        var wrong = await client.PostAsJsonAsync(
            $"/api/v1/review/{row.Id}/accept",
            new { entryId = Guid.CreateVersion7(), split = new[] { new { categoryId = rent, amount = "-20000.00" } } },
            Requests.Cancellation);
        var entry = await AcceptAsync(client, row.Id, new
        {
            entryId = Guid.CreateVersion7(),
            split = new[] { new { categoryId = rent, amount = "-23000.00" }, new { categoryId = power, amount = "-2000.00" } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Contains("-20000.00", await wrong.Content.ReadAsStringAsync(Requests.Cancellation));
        Assert.Contains(entry.Lines, line => line.CategoryId == power && line.Amount == "2000.00");
    }

    [Fact]
    public async Task RowsFromTwoStatementsBecomeOneTransfer()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Savings", "INR");
        var card = await AccountAsync(client, "Card", "INR");
        await ImportAsync(client, savings, await UploadAsync(client, "Date,Details,Amount\n10/12/2026,CARD PAYMENT,-5000.00\n", "savings.csv"));
        await ImportAsync(client, card, await UploadAsync(client, "Date,Details,Amount\n11/12/2026,PAYMENT RECEIVED,5000.00\n", "card.csv"));
        var review = await ReviewAsync(client);
        var fromSavings = review.Rows.Single(row => row.AccountId == savings);

        var transfer = await client.PostAsJsonAsync(
            $"/api/v1/review/{fromSavings.Id}/transfer",
            new { entryId = Guid.CreateVersion7(), otherRowId = fromSavings.Transfers.Single().RowId },
            Requests.Cancellation);
        var entry = await transfer.ReadAsync<EntryView>();
        var after = await ReviewAsync(client);

        Assert.Equal(card, fromSavings.Transfers.Single().AccountId);
        Assert.Equal(HttpStatusCode.Created, transfer.StatusCode);
        Assert.Equal(2, entry.Lines.Count(line => line.Kind == "account"));
        Assert.DoesNotContain(entry.Lines, line => line.Kind is "uncategorized" or "category");
        Assert.Equal(0, after.Waiting);
    }

    [Fact]
    public async Task ATransferBetweenCurrenciesKeepsBothAmounts()
    {
        var client = await SignedInAsync();
        var dollars = await AccountAsync(client, "Dollars", "USD");
        var savings = await AccountAsync(client, "Savings", "INR");
        await ImportAsync(client, dollars, await UploadAsync(client, "Date,Details,Amount\n10/12/2026,WIRE OUT,-100.00\n", "usd.csv"));
        await ImportAsync(client, savings, await UploadAsync(client, "Date,Details,Amount\n12/12/2026,WIRE IN,9230.14\n", "inr.csv"));
        var review = await ReviewAsync(client);
        var wireOut = review.Rows.Single(row => row.AccountId == dollars);
        var wireIn = review.Rows.Single(row => row.AccountId == savings);

        var entry = await (await client.PostAsJsonAsync(
            $"/api/v1/review/{wireOut.Id}/transfer",
            new { entryId = Guid.CreateVersion7(), otherRowId = wireIn.Id },
            Requests.Cancellation)).ReadAsync<EntryView>();

        Assert.Empty(wireOut.Transfers);
        Assert.Contains(entry.Lines, line => line.AccountId == savings && line.Amount == "9230.14");
        Assert.Contains(entry.Lines, line => line.Kind == "exchange" && line.Currency == "USD" && line.Amount == "100.00");
    }

    [Fact]
    public async Task ARowAlreadyInTheLedgerIsLinkedNotDuplicated()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Savings", "INR");
        var manual = Guid.CreateVersion7();
        var created = await client.PostAsJsonAsync(
            "/api/v1/entries",
            new { id = manual, bookedOn = "2026-12-02", payee = "Grocer", lines = new object[] { new { accountId = savings, amount = "-450.00" }, new { amount = "450.00" } } },
            Requests.Cancellation);
        await ImportAsync(client, savings, await UploadAsync(client, Statement));
        var row = (await ReviewAsync(client)).Rows.Single(item => item.Payee == "UPI GROCER");

        await PostAsync(client, $"/api/v1/review/{row.Id}/link", new { entryId = manual }, HttpStatusCode.NoContent);
        var sources = await client.GetFromJsonAsync<List<Source>>($"/api/v1/entries/{manual}/sources", Requests.Cancellation);
        var accountSources = await client.GetFromJsonAsync<AccountSources>($"/api/v1/accounts/{savings}/sources", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(manual, row.Matches.Single().EntryId);
        Assert.Equal("linked", sources!.Single().Status);
        Assert.Equal((1, 0), (accountSources!.Imported, accountSources.ByHand));
    }

    [Fact]
    public async Task UndoingAnAcceptanceRemovesTheEntryAndReopensTheRow()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Savings", "INR");
        await ImportAsync(client, savings, await UploadAsync(client, Statement));
        var row = (await ReviewAsync(client)).Rows[0];
        var entry = await AcceptAsync(client, row.Id, null);

        await PostAsync(client, $"/api/v1/review/{row.Id}/restore", null, HttpStatusCode.NoContent);
        var gone = await client.GetAsync($"/api/v1/entries/{entry.Id}", Requests.Cancellation);
        var review = await ReviewAsync(client);

        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        Assert.Equal(3, review.Waiting);
    }

    [Fact]
    public async Task AcceptingTwiceWithTheSameEntryIdIsHarmless()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Savings", "INR");
        await ImportAsync(client, savings, await UploadAsync(client, Statement));
        var row = (await ReviewAsync(client)).Rows[0];
        var request = new { entryId = Guid.CreateVersion7() };

        var first = await client.PostAsJsonAsync($"/api/v1/review/{row.Id}/accept", request, Requests.Cancellation);
        var second = await client.PostAsJsonAsync($"/api/v1/review/{row.Id}/accept", request, Requests.Cancellation);
        var other = await client.PostAsJsonAsync($"/api/v1/review/{row.Id}/accept", new { entryId = Guid.CreateVersion7() }, Requests.Cancellation);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, other.StatusCode);
    }

    [Fact]
    public async Task OthersInTheHouseholdSeeNothingFromAnUnsharedAccount()
    {
        var asha = await SignedInAsync();
        await asha.CreateMember("ravi");
        var ravi = factory.CreateClient();
        await ravi.SignIn("ravi");
        var savings = await AccountAsync(asha, "Savings", "INR");
        var file = await UploadAsync(asha, Statement);
        var batch = await ImportAsync(asha, savings, file);
        var row = (await ReviewAsync(asha)).Rows[0];

        var download = await ravi.GetAsync($"/api/v1/files/{file.Sha256}", Requests.Cancellation);
        var detail = await ravi.GetAsync($"/api/v1/imports/{batch.Id}", Requests.Cancellation);
        var review = await ReviewAsync(ravi);
        var skip = await ravi.PostAsync($"/api/v1/review/{row.Id}/skip", null, Requests.Cancellation);
        var import = await ravi.PostAsJsonAsync(
            "/api/v1/imports",
            new { id = Guid.CreateVersion7(), accountId = savings, sha256 = file.Sha256, mapping = file.Guess },
            Requests.Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, download.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);
        Assert.Equal(0, review.Waiting);
        Assert.Equal(HttpStatusCode.NotFound, skip.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, import.StatusCode);
    }

    [Fact]
    public async Task FilesOverTheLimitAreRefused()
    {
        var client = await SignedInAsync();

        var response = await client.PostAsync(
            "/api/v1/files?name=huge.csv",
            new ByteArrayContent(new byte[20 * 1024 * 1024 + 1]),
            Requests.Cancellation);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task AnXlsxStatementImports()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Savings", "INR");
        var workbook = Workbooks.Create(
            """
            <row r="1"><c r="A1" t="inlineStr"><is><t>Date</t></is></c><c r="B1" t="inlineStr"><is><t>Description</t></is></c><c r="C1" t="inlineStr"><is><t>Amount</t></is></c></row>
            <row r="2"><c r="A2" s="1"><v>46357</v></c><c r="B2" t="inlineStr"><is><t>Bakery</t></is></c><c r="C2" s="2"><v>-120.5</v></c></row>
            """,
            "");
        var upload = await client.PostAsync("/api/v1/files?name=statement.xlsx", new ByteArrayContent(workbook), Requests.Cancellation);
        var file = await upload.ReadAsync<FileView>();

        await ImportAsync(client, savings, file);
        var row = (await ReviewAsync(client)).Rows.Single();

        Assert.Equal("xlsx", file.Format);
        Assert.Equal((new DateOnly(2026, 12, 1), "-120.50"), (row.BookedOn, row.Amount.Amount));
    }

    [Fact]
    public async Task AStatementInAKnownLayoutImportsWithoutChoosingColumns()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Kotak savings", "INR");
        var kotak = File.ReadAllText(Path.Combine(FormatFixtures.Folder, "in-kotak-bank-account", "fixtures", "statement.csv"));

        var file = await UploadAsync(client, kotak);
        var first = await ImportFormatAsync(client, savings, file, "in-kotak-bank-account", HttpStatusCode.Created);
        var again = await ImportFormatAsync(client, savings, await UploadAsync(client, kotak), "in-kotak-bank-account", HttpStatusCode.Created);
        var row = (await ReviewAsync(client)).Rows[0];
        var entry = await AcceptAsync(client, row.Id, null);
        var source = (await client.GetFromJsonAsync<List<Source>>($"/api/v1/entries/{entry.Id}/sources", Requests.Cancellation))!.Single();

        Assert.Equal(("in-kotak-bank-account", "Kotak Mahindra Bank account statement"), (file.Recognised!.Id, file.Recognised.Name));
        Assert.Equal((5, 0), (first.Added, first.Unreadable));
        Assert.Equal((0, 5), (again.Added, again.Duplicates));
        Assert.Equal("in-kotak-bank-account/2", source.Parser);
        Assert.Equal("Dr / Cr", source.Header[5]);
    }

    [Fact]
    public async Task AnOfxStatementImportsOnlyIntoAnAccountInItsCurrency()
    {
        var client = await SignedInAsync();
        var rupees = await AccountAsync(client, "Savings", "INR");
        var dollars = await AccountAsync(client, "Checking", "USD");
        var ofx = File.ReadAllText(Path.Combine(FormatFixtures.Folder, "ofx", "fixtures", "checking.ofx"));
        var file = await UploadAsync(client, ofx, "checking.ofx");

        var wrongCurrency = await PostImportAsync(client, new { id = Guid.CreateVersion7(), accountId = rupees, sha256 = file.Sha256, formatId = "ofx" });
        var withColumns = await PostImportAsync(client, new { id = Guid.CreateVersion7(), accountId = dollars, sha256 = file.Sha256, mapping = MappingFor(4) });
        var batch = await ImportFormatAsync(client, dollars, file, "ofx", HttpStatusCode.Created);

        Assert.Equal(("ofx", "USD", 5), (file.Format, file.Currency, file.RowCount));
        Assert.Contains("This statement is in USD, but Savings is kept in INR.", await wrongCurrency.Content.ReadAsStringAsync(Requests.Cancellation));
        Assert.Contains("Columns can only be chosen for CSV and Excel files.", await withColumns.Content.ReadAsStringAsync(Requests.Cancellation));
        Assert.Equal(5, batch.Added);
        Assert.Equal("application/x-ofx", (await client.GetAsync($"/api/v1/files/{file.Sha256}", Requests.Cancellation)).Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task AFileIsNotImportedInAFormatItIsNotIn()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Savings", "INR");
        var file = await UploadAsync(client, Statement);

        var response = await PostImportAsync(client, new { id = Guid.CreateVersion7(), accountId = savings, sha256 = file.Sha256, formatId = "in-hdfc-bank-account" });

        Assert.Null(file.Recognised);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("This file is not in that format.", await response.Content.ReadAsStringAsync(Requests.Cancellation));
    }

    [Fact]
    public async Task AScrambledCopyKeepsTheLayoutButNotTheDetails()
    {
        var client = await SignedInAsync();
        var file = await UploadAsync(client, Statement, "my-bank.csv");
        var ofx = await UploadAsync(client, File.ReadAllText(Path.Combine(FormatFixtures.Folder, "ofx", "fixtures", "checking.ofx")), "checking.ofx");

        var response = await client.GetAsync($"/api/v1/files/{file.Sha256}/scrambled", Requests.Cancellation);
        var lines = (await response.Content.ReadAsStringAsync(Requests.Cancellation)).Split("\r\n");
        var forOfx = await client.GetAsync($"/api/v1/files/{ofx.Sha256}/scrambled", Requests.Cancellation);

        Assert.Equal("my-bank-scrambled.csv", response.Content.Headers.ContentDisposition!.FileName);
        Assert.Equal("Txn Date,Narration,Ref No,Withdrawal,Deposit,Balance", lines[1]);
        Assert.StartsWith("01/12/2026,UPI ", lines[2], StringComparison.Ordinal);
        Assert.DoesNotContain("GROCER", lines[2], StringComparison.Ordinal);
        Assert.Matches(@",\d{3}\.\d{2},,\d{4}\.\d{2}$", lines[2]);
        Assert.Equal(HttpStatusCode.BadRequest, forOfx.StatusCode);
    }

    [Fact]
    public async Task TheFormatsDabuReadsAreListed()
    {
        var client = await SignedInAsync();

        var formats = (await client.GetFromJsonAsync<List<FormatView>>("/api/v1/formats", Requests.Cancellation))!;

        Assert.True(formats.Count >= 15);
        Assert.Contains(formats, format => format is { Id: "in-hdfc-bank-account", Country: "IN", File: "table" });
        Assert.Contains(formats, format => format is { Id: "mt940", File: "mt940" });
    }

    [Fact]
    public async Task APasswordProtectedPdfIsReadWithThePasswordWhichIsNeverKept()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "ICICI savings", "INR");
        var pdf = await File.ReadAllBytesAsync(Path.Combine(FormatFixtures.Folder, "in-icici-bank-account-pdf", "fixtures", "statement.pdf"), Requests.Cancellation);

        var withoutPassword = await UploadPdfAsync(client, pdf, null);
        var wrongPassword = await UploadPdfAsync(client, pdf, "wrong");
        var upload = await UploadPdfAsync(client, pdf, "arju1401");
        var file = await upload.ReadAsync<FileView>();
        var importWithout = await PostImportAsync(client, new { id = Guid.CreateVersion7(), accountId = savings, sha256 = file.Sha256, formatId = file.Recognised!.Id });
        var import = await PostImportAsync(
            client,
            new { id = Guid.CreateVersion7(), accountId = savings, sha256 = file.Sha256, formatId = file.Recognised.Id, password = "arju1401" });
        var stored = await client.GetByteArrayAsync($"/api/v1/files/{file.Sha256}", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, withoutPassword.StatusCode);
        Assert.Contains("\"passwordRequired\":true", await withoutPassword.Content.ReadAsStringAsync(Requests.Cancellation));
        Assert.Contains("That password does not open this PDF.", await wrongPassword.Content.ReadAsStringAsync(Requests.Cancellation));
        Assert.Equal(("pdf", "in-icici-bank-account-pdf"), (file.Format, file.Recognised.Id));
        Assert.Equal(HttpStatusCode.BadRequest, importWithout.StatusCode);
        Assert.Equal(5, (await import.ReadAsync<Batch>()).Added);
        Assert.Equal(pdf, stored);
    }

    public async ValueTask DisposeAsync() => await factory.DisposeAsync();

    private async Task<HttpClient> SignedInAsync()
    {
        var client = factory.CreateClient();
        await client.CreateFirstAccount();
        return client;
    }

    private static async Task<Guid> AccountAsync(HttpClient client, string name, string currency)
    {
        var id = Guid.CreateVersion7();
        var response = await client.PostAsJsonAsync("/api/v1/accounts", new { id, name, kind = "bank", currency }, Requests.Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return id;
    }

    private static async Task<Guid> CategoryAsync(HttpClient client, string name)
    {
        var id = Guid.CreateVersion7();
        var response = await client.PostAsJsonAsync("/api/v1/categories", new { id, name }, Requests.Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return id;
    }

    private static async Task<FileView> UploadAsync(HttpClient client, string csv, string name = "statement.csv")
    {
        var response = await client.PostAsync($"/api/v1/files?name={name}", new ByteArrayContent(Encoding.UTF8.GetBytes(csv)), Requests.Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<FileView>();
    }

    private static async Task<Batch> ImportAsync(HttpClient client, Guid accountId, FileView file)
    {
        var response = await client.PostAsJsonAsync(
            "/api/v1/imports",
            new { id = Guid.CreateVersion7(), accountId, sha256 = file.Sha256, mapping = file.Guess },
            Requests.Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsync<Batch>();
    }

    private static async Task<Batch> ImportFormatAsync(HttpClient client, Guid accountId, FileView file, string formatId, HttpStatusCode expected)
    {
        var response = await PostImportAsync(client, new { id = Guid.CreateVersion7(), accountId, sha256 = file.Sha256, formatId });
        Assert.Equal(expected, response.StatusCode);
        return await response.ReadAsync<Batch>();
    }

    private static Task<HttpResponseMessage> UploadPdfAsync(HttpClient client, byte[] pdf, string? password)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/files?name=statement.pdf") { Content = new ByteArrayContent(pdf) };
        if (password is not null)
        {
            request.Headers.Add("X-Statement-Password", password);
        }

        return client.SendAsync(request, Requests.Cancellation);
    }

    private static Task<HttpResponseMessage> PostImportAsync(HttpClient client, object request) =>
        client.PostAsJsonAsync("/api/v1/imports", request, Requests.Cancellation);

    private static object MappingFor(int columns) => new
    {
        headerRows = 1,
        dateColumn = 0,
        dateOrder = "DayMonthYear",
        amountColumn = columns - 1,
        negateAmounts = false,
        decimalComma = false,
        payeeColumn = 1,
    };

    private static async Task<Review> ReviewAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Review>("/api/v1/review", Requests.Cancellation))!;

    private static async Task<EntryView> AcceptAsync(HttpClient client, Guid rowId, object? request)
    {
        var response = await client.PostAsJsonAsync($"/api/v1/review/{rowId}/accept", request ?? new { entryId = Guid.CreateVersion7() }, Requests.Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsync<EntryView>();
    }

    private static async Task PostAsync(HttpClient client, string path, object? body, HttpStatusCode expected)
    {
        var response = body is null ? await client.PostAsync(path, null, Requests.Cancellation) : await client.PostAsJsonAsync(path, body, Requests.Cancellation);
        Assert.Equal(expected, response.StatusCode);
    }

    private sealed record FileView(string Sha256, string Name, string Format, int RowCount, JsonElement? Guess, FormatView? Recognised, string? Currency);

    private sealed record FormatView(string Id, string Name, string? Country, string File);

    private sealed record Batch(Guid Id, int Read, int Added, int Duplicates, int Unreadable, int Pending);

    private sealed record Unreadable(int LineNumber, List<string> Cells, string Problem);

    private sealed record BatchDetail(Batch Batch, List<Unreadable> Problems);

    private sealed record Sum(string Amount, string Currency);

    private sealed record Candidate(Guid RowId, Guid AccountId);

    private sealed record Match(Guid EntryId);

    private sealed record ReviewItem(Guid Id, Guid AccountId, DateOnly BookedOn, Sum Amount, string? Payee, List<Candidate> Transfers, List<Match> Matches);

    private sealed record Review(int Waiting, List<ReviewItem> Rows);

    private sealed record Line(string Kind, Guid? AccountId, Guid? CategoryId, string Amount, string Currency);

    private sealed record EntryView(Guid Id, DateOnly BookedOn, string? Payee, List<Line> Lines);

    private sealed record Source(Guid BatchId, string FileName, int LineNumber, string Parser, List<string> Header, List<string> Cells, string Status);

    private sealed record AccountSources(int Imported, int ByHand);
}
