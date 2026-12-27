using System.Net;
using System.Net.Http.Json;
using System.Text;
using Dabu.Core.Imports;
using Dabu.Core.Mail;
using Dabu.Tests.Support;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Dabu.Tests;

public sealed class MailApiTests : IAsyncDisposable
{
    private const string MailPassword = "app-password-for-tests";

    private readonly FakeMailbox mailbox = new();
    private readonly DabuFactory factory;

    public MailApiTests()
    {
        factory = new DabuFactory { TestServices = services => services.AddSingleton<IMailbox>(mailbox) };
    }

    [Fact]
    public async Task BankAlertsFromTheMailboxWaitForReviewOnceTheirAccountIsKnown()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "HDFC savings", null);
        mailbox.Messages.AddRange([Fixture("in-hdfc-bank-alert", "debit.eml"), Fixture("in-hdfc-bank-alert", "credit.eml"),
            Fixture("in-hdfc-bank-alert", "not-a-transaction.eml"), Mail("news@example.com", "Weekly news", "Nothing to see.")]);

        var connected = await ConnectAsync(client);
        var placed = await PlaceAsync(client, "in-hdfc-bank-alert", "1234", savings);
        var review = await ReviewAsync(client);

        Assert.Null(connected.Connection!.LastError);
        Assert.Equal(2, connected.Connection.AlertsFound);
        Assert.Equal(("HDFC Bank account alert", "1234", 2), (connected.Unplaced.Single().FormatName, connected.Unplaced.Single().Hint, connected.Unplaced.Single().Count));
        Assert.Empty(placed.Unplaced);
        Assert.Equal(["-1250.00", "1200.00"], review.Rows.Select(row => row.Amount.Amount));
        Assert.All(review.Rows, row => Assert.StartsWith("HDFC Bank account alert", row.FileName, StringComparison.Ordinal));
        Assert.Equal(MailPassword, mailbox.PasswordsSeen.Single());
    }

    [Fact]
    public async Task CheckingAgainAddsNoAlertTwice()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "HDFC savings", null);
        mailbox.Messages.Add(Fixture("in-hdfc-bank-alert", "debit.eml"));
        await ConnectAsync(client);
        await PlaceAsync(client, "in-hdfc-bank-alert", "1234", savings);

        var again = await (await client.PostAsync("/api/v1/mail/check", null, Requests.Cancellation)).ReadAsync<MailView>();

        Assert.Equal(1, again.Connection!.AlertsFound);
        Assert.Equal(1, (await ReviewAsync(client)).Waiting);
    }

    [Fact]
    public async Task TheMailboxPasswordIsStoredEncryptedAndNeverShown()
    {
        var client = await SignedInAsync();

        await ConnectAsync(client);
        var view = await client.GetStringAsync("/api/v1/mail", Requests.Cancellation);
        SqliteConnection.ClearAllPools();
        var stored = Directory.GetFiles(factory.DataRoot, "dabu.db*").Select(File.ReadAllBytes).SelectMany(bytes => bytes).ToArray();
        var keyFile = Path.Combine(factory.DataRoot, "keys", "secrets.key");

        Assert.DoesNotContain(MailPassword, view, StringComparison.Ordinal);
        Assert.Equal(-1, Encoding.UTF8.GetString(stored).IndexOf(MailPassword, StringComparison.Ordinal));
        Assert.Equal(32, new FileInfo(keyFile).Length);
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(keyFile));
        }
    }

    [Fact]
    public async Task ChangingTheMailboxWithoutRetypingThePasswordKeepsIt()
    {
        var client = await SignedInAsync();
        await ConnectAsync(client);

        var response = await client.PutAsJsonAsync(
            "/api/v1/mail",
            new { host = "imap.example.org", port = 143, security = "StartTls", userName = "arjun@example.com", password = (string?)null },
            Requests.Cancellation);
        var view = await response.ReadAsync<MailView>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(view.Connection!.LastError);
        Assert.Equal([MailPassword, MailPassword], mailbox.PasswordsSeen);
    }

    [Fact]
    public async Task AMailboxThatCannotBeReadSaysWhy()
    {
        var client = await SignedInAsync();
        mailbox.Failure = new MailUnavailableException("The mail server did not accept the user name or password.");

        var view = await ConnectAsync(client);

        Assert.Equal("The mail server did not accept the user name or password.", view.Connection!.LastError);
    }

    [Fact]
    public async Task AStatementReplacesItsAlertsAndMovesAcceptedOnesToTheBanksDate()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Kotak savings", "20000.00");
        mailbox.Messages.AddRange([
            Fixture("in-kotak-bank-alert", "debit.eml"),
            Mail("BankAlerts@kotak.com", "Kotak Bank: transaction alert",
                "Your account xx1234 is credited with Rs. 70,000.00 on 31-03-2026 from NEFT EXAMPLE TECHNOLOGIES. Reference no: EXMPN26091000001."),
        ]);
        await ConnectAsync(client);
        await PlaceAsync(client, "in-kotak-bank-alert", "1234", savings);
        var salary = (await ReviewAsync(client)).Rows.Single(row => row.Amount.Amount == "70000.00");
        var entry = await AcceptAsync(client, salary.Id);

        var batch = await ImportKotakAsync(client, savings);
        var review = await ReviewAsync(client);
        var moved = await client.GetFromJsonAsync<EntryView>($"/api/v1/entries/{entry}", Requests.Cancellation);
        var sources = await client.GetFromJsonAsync<List<Source>>($"/api/v1/entries/{entry}/sources", Requests.Cancellation);

        Assert.Equal((5, 2), (batch.Added, batch.FromAlerts));
        Assert.Equal(4, review.Waiting);
        Assert.DoesNotContain(review.Rows, row => row.FileName.EndsWith(".eml", StringComparison.Ordinal));
        Assert.Equal(new DateOnly(2026, 4, 1), moved!.BookedOn);
        Assert.Equal(["in-kotak-bank-account/2", "in-kotak-bank-alert/1"], sources!.Select(source => source.Parser).Order());

        await client.DeleteAsync($"/api/v1/imports/{batch.Id}", Requests.Cancellation);
        var afterDiscard = await ReviewAsync(client);

        Assert.Equal("-450.00", afterDiscard.Rows.Single().Amount.Amount);
    }

    [Fact]
    public async Task AnAlertForARowAlreadyImportedFromAStatementIsNotAddedAgain()
    {
        var client = await SignedInAsync();
        var savings = await AccountAsync(client, "Kotak savings", "20000.00");
        await ImportKotakAsync(client, savings);
        mailbox.Messages.Add(Fixture("in-kotak-bank-alert", "debit.eml"));

        await ConnectAsync(client);
        await PlaceAsync(client, "in-kotak-bank-alert", "1234", savings);

        Assert.Equal(5, (await ReviewAsync(client)).Waiting);
    }

    [Fact]
    public async Task AlertsCanOnlyBePlacedInAnAccountOfYoursAndOnlyYourMailIsShown()
    {
        var asha = await SignedInAsync();
        await asha.CreateMember("ravi");
        var ravi = factory.CreateClient();
        await ravi.SignIn("ravi");
        var savings = await AccountAsync(asha, "HDFC savings", null);
        mailbox.Messages.Add(Fixture("in-hdfc-bank-alert", "debit.eml"));
        await ConnectAsync(asha);

        var place = await ravi.PostAsJsonAsync(
            "/api/v1/mail/alerts/place",
            new { formatId = "in-hdfc-bank-alert", hint = "1234", accountId = savings },
            Requests.Cancellation);
        var raviView = await ravi.GetFromJsonAsync<MailView>("/api/v1/mail", Requests.Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, place.StatusCode);
        Assert.Null(raviView!.Connection);
        Assert.Empty(raviView.Unplaced);
    }

    public async ValueTask DisposeAsync() => await factory.DisposeAsync();

    private static byte[] Fixture(string format, string name) =>
        File.ReadAllBytes(Path.Combine(FormatFixtures.Folder, format, "fixtures", name));

    private static byte[] Mail(string from, string subject, string body) =>
        Encoding.UTF8.GetBytes(
            $"From: <{from}>\r\nTo: arjun@example.com\r\nSubject: {subject}\r\nDate: Tue, 31 Mar 2026 18:00:00 +0530\r\n" +
            $"Message-ID: <{Guid.NewGuid():N}@example.com>\r\nContent-Type: text/plain; charset=utf-8\r\n\r\n{body}\r\n");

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
            new { id, name, kind = "bank", currency = "INR", openingBalance, openingOn = "2026-03-30" },
            Requests.Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return id;
    }

    private static async Task<MailView> ConnectAsync(HttpClient client)
    {
        var response = await client.PutAsJsonAsync(
            "/api/v1/mail",
            new { host = "mail.example.com", port = 993, security = "Tls", userName = "arjun@example.com", password = MailPassword },
            Requests.Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<MailView>();
    }

    private static async Task<MailView> PlaceAsync(HttpClient client, string formatId, string hint, Guid accountId)
    {
        var response = await client.PostAsJsonAsync("/api/v1/mail/alerts/place", new { formatId, hint, accountId }, Requests.Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<MailView>();
    }

    private static async Task<Review> ReviewAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Review>("/api/v1/review", Requests.Cancellation))!;

    private static async Task<Guid> AcceptAsync(HttpClient client, Guid rowId)
    {
        var entryId = Guid.CreateVersion7();
        var response = await client.PostAsJsonAsync($"/api/v1/review/{rowId}/accept", new { entryId }, Requests.Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return entryId;
    }

    private static async Task<Batch> ImportKotakAsync(HttpClient client, Guid accountId)
    {
        var upload = await client.PostAsync(
            "/api/v1/files?name=kotak.csv",
            new ByteArrayContent(Fixture("in-kotak-bank-account", "statement.csv")),
            Requests.Cancellation);
        var file = await upload.ReadAsync<Uploaded>();
        var response = await client.PostAsJsonAsync(
            "/api/v1/imports",
            new { id = Guid.CreateVersion7(), accountId, sha256 = file.Sha256, formatId = "in-kotak-bank-account" },
            Requests.Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsync<Batch>();
    }

    private sealed class FakeMailbox : IMailbox
    {
        public List<byte[]> Messages { get; } = [];

        public List<string> PasswordsSeen { get; } = [];

        public MailUnavailableException? Failure { get; set; }

        public Task<MailFetch> FetchAsync(MailConnection connection, string password, Func<string, bool> isWanted, CancellationToken cancellationToken)
        {
            PasswordsSeen.Add(password);
            if (Failure is { } failure)
            {
                throw failure;
            }

            var wanted = Messages.Where(message => isWanted(AlertMail.Read(message).From)).ToList();
            return Task.FromResult(new MailFetch(1, Messages.Count, wanted));
        }
    }

    private sealed record Money(string Amount, string Currency);

    private sealed record Row(Guid Id, string FileName, Money Amount);

    private sealed record Review(int Waiting, List<Row> Rows);

    private sealed record Connection(string? LastError, int AlertsFound);

    private sealed record Unplaced(string FormatId, string FormatName, string Hint, int Count);

    private sealed record MailView(Connection? Connection, List<Unplaced> Unplaced);

    private sealed record Uploaded(string Sha256);

    private sealed record Batch(Guid Id, int Added, int FromAlerts);

    private sealed record EntryView(Guid Id, DateOnly BookedOn);

    private sealed record Source(string Parser);
}
