using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Dabu.Core.Audit;
using Dabu.Core.Budgets;
using Dabu.Core.Imports;
using Dabu.Core.Imports.Formats;
using Dabu.Core.Ledger;
using Dabu.Core.Money;
using Dabu.Core.Recurring;
using Dabu.Core.Statements;
using Dabu.Core.Users;
using Dabu.Data;
using Dabu.Data.Migrations;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

if (args.Length != 2 || !int.TryParse(args[1], out var entryCount))
{
    Console.Error.WriteLine("Usage: Dabu.Bench <empty scratch folder> <number of entries>");
    return 2;
}

var root = Path.GetFullPath(args[0]);
if (Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any())
{
    Console.Error.WriteLine($"{root} is not empty. Point the benchmark at a new scratch folder.");
    return 2;
}

Directory.CreateDirectory(root);
var directory = new DataDirectory(root);
var services = new ServiceCollection()
    .AddLogging()
    .AddSingleton(TimeProvider.System)
    .AddDabuData(_ => directory)
    .BuildServiceProvider();
services.GetRequiredService<Migrator>().Apply(Migrator.Embedded);

var seed = await Seed.CreateAsync(services);
var loadTime = Stopwatch.StartNew();
await Seed.BulkLoadAsync(directory, seed, entryCount);
await services.GetRequiredService<IEntryStore>().RebuildMonthTotalsAsync(seed.HouseholdId, CancellationToken.None);
Console.WriteLine($"Loaded {entryCount:N0} entries in {loadTime.Elapsed.TotalSeconds:F1} s; database {new FileInfo(directory.DatabaseFile).Length / 1e6:F0} MB.");

var entries = services.GetRequiredService<IEntryStore>();
var accounts = services.GetRequiredService<IAccountStore>();
var spending = services.GetRequiredService<ISpendingStore>();
var everything = new SpendingScope(seed.HouseholdId, seed.AccountIds);
var oneAccountHidden = new SpendingScope(seed.HouseholdId, seed.AccountIds[1..]);
var middle = new EntryCursor(new DateOnly(2018, 6, 1), Guid.Empty);
var results = new List<Measurement>
{
    await Measure.ReadAsync("Ledger page, newest 50", directory, 25, 2,
        () => entries.ListForAccountAsync(seed.AccountIds[0], EntryFilter.None, null, 50, CancellationToken.None)),
    await Measure.ReadAsync("Ledger page, deep in history", directory, 25, 2,
        () => entries.ListForAccountAsync(seed.AccountIds[0], EntryFilter.None, middle, 50, CancellationToken.None)),
    await Measure.ReadAsync("Search one word, newest 50", directory, 150, 35,
        () => entries.SearchAsync(seed.HouseholdId, "\"swiggy\"*", seed.AccountIds, null, 50, CancellationToken.None)),
    await Measure.ReadAsync("Search two words, newest 50", directory, 150, 35,
        () => entries.SearchAsync(seed.HouseholdId, "\"salary\"* AND \"7\"*", seed.AccountIds, null, 50, CancellationToken.None)),
    await Measure.ReadAsync("Balances of every account", directory, 25, 15,
        () => accounts.BalancesAsync(seed.AccountIds, CancellationToken.None)),
    await Measure.ReadAsync("A month from the 25th, 80 categories", directory, 25, 15,
        () => spending.ByCategoryAsync(everything, seed.CategoryIds, new DateOnly(2025, 5, 25), new DateOnly(2025, 6, 24), 25, CancellationToken.None)),
    await Measure.ReadAsync("A year from the 25th, 10 categories", directory, 25, 15,
        () => spending.ByCategoryAsync(everything, seed.CategoryIds[..10], new DateOnly(2024, 4, 25), new DateOnly(2025, 4, 24), 25, CancellationToken.None)),
    await Measure.ReadAsync("The same month with an account hidden", directory, 150, 35,
        () => spending.ByCategoryAsync(oneAccountHidden, seed.CategoryIds, new DateOnly(2025, 5, 25), new DateOnly(2025, 6, 24), 25, CancellationToken.None)),
    await Measure.WritesAsync("Create one entry", 10, 200, index => entries.CreateAsync(
        Seed.Expense(seed, index), seed.Actor, CancellationToken.None)),
};

var imports = services.GetRequiredService<IImportStore>();
var statement = Seed.Statement(10_000, 11);
results.Add(await Measure.OnceAsync("Import 10,000 statement rows", 3000, () => Seed.ImportAsync(imports, seed, statement, BatchSource.File)));
results.Add(await Measure.OnceAsync("Import the same 10,000 rows again", 3000, () => Seed.ImportAsync(imports, seed, statement, BatchSource.File)));
results.Add(await Measure.OnceAsync("Import 10,000 OFX transactions", 3000, () => Seed.ImportAsync(imports, seed, Seed.Ofx(10_000), BatchSource.File)));
var alerted = Seed.Statement(10_000, 17);
await Seed.ImportAsync(imports, seed, alerted, BatchSource.Alert);
results.Add(await Measure.OnceAsync("Import 10,000 rows alerts brought in", 3000, () => Seed.ImportAsync(imports, seed, alerted, BatchSource.File)));
results.Add(await Measure.ReadAsync("Review set of 25 with matches", directory, 150, 30, async () =>
{
    var pending = await imports.PendingAsync(seed.HouseholdId, seed.AccountIds, 25, CancellationToken.None);
    foreach (var row in pending.Rows)
    {
        await imports.TransferCandidatesAsync(row, seed.AccountIds, CancellationToken.None);
        await imports.LedgerMatchesAsync(row, CancellationToken.None);
    }

    return pending.Waiting;
}));

var statements = services.GetRequiredService<IStatementStore>();
for (var month = 1; month <= LedgerCheck.StatementsChecked; month++)
{
    var monthEnd = new Statement(Guid.CreateVersion7(), seed.HouseholdId, seed.AccountIds[0], null, null, new DateOnly(2025, month, 28), null, 0, "INR",
        seed.UserId, DateTimeOffset.UtcNow);
    await statements.AddAsync(monthEnd, seed.Actor, CancellationToken.None);
}

var ledgerCheck = new LedgerCheck(statements, entries, imports);
results.Add(await Measure.ReadAsync("Reconcile an account, 12 statements", directory, 150, 30, async () =>
    await ledgerCheck.ReconcileAsync(seed.AccountIds[0], CancellationToken.None)));

var recurring = services.GetRequiredService<IRecurringStore>();
results.Add(await Measure.ReadAsync("Find recurring payments, 400 days", directory, 1500, 600, async () =>
{
    var to = new DateOnly(2026, 12, 31);
    var charges = await recurring.ChargesAsync(seed.AccountIds, to.AddDays(-400), to, CancellationToken.None);
    return RecurringDetector.Detect(charges, new HashSet<(Guid, string)>()).Count;
}));

Console.WriteLine();
Console.WriteLine($"{"Measurement",-40} {"Cold ms",9} {"Warm ms",9} {"Budget ms",16}  Result");
foreach (var result in results)
{
    Console.WriteLine(result);
}

return results.All(result => result.WithinBudget) ? 0 : 1;

internal sealed record SeedData(Guid HouseholdId, Guid UserId, Actor Actor, Guid[] AccountIds, string[] Currencies, Guid[] CategoryIds);

internal static class Seed
{
    private static readonly string[] Payees =
    [
        "Swiggy", "Zomato", "BigBasket", "Amazon", "Flipkart", "Uber", "IRCTC", "Airtel", "Tesco", "Lidl",
        "Starbucks", "Netflix", "Shell", "Apollo Pharmacy", "DMart", "Zepto", "Rent", "Salary",
    ];

    public static async Task<SeedData> CreateAsync(IServiceProvider services)
    {
        var now = DateTimeOffset.UtcNow;
        var user = new User(Guid.CreateVersion7(now), Guid.CreateVersion7(now), "bench", "Bench", "not a password", UserRole.Admin, now, null);
        var actor = new Actor(user.Id, null);
        await services.GetRequiredService<IUserStore>().TryCreateFirstAsync(user, "Home", actor, CancellationToken.None);

        string[] currencies = ["INR", "INR", "INR", "INR", "INR", "INR", "INR", "INR", "GBP", "GBP", "USD", "USD"];
        var accountIds = new Guid[currencies.Length];
        for (var index = 0; index < currencies.Length; index++)
        {
            var account = new Account(Guid.CreateVersion7(now), user.HouseholdId, user.Id, $"Account {index + 1}", AccountKind.Bank, currencies[index], now, null);
            await services.GetRequiredService<IAccountStore>().CreateAsync(account, null, actor, CancellationToken.None);
            accountIds[index] = account.Id;
        }

        var categoryIds = new Guid[80];
        for (var index = 0; index < categoryIds.Length; index++)
        {
            var category = new Category(Guid.CreateVersion7(now), user.HouseholdId, null, $"Category {index + 1}", now);
            await services.GetRequiredService<ICategoryStore>().TryCreateAsync(category, actor, CancellationToken.None);
            categoryIds[index] = category.Id;
        }

        return new SeedData(user.HouseholdId, user.Id, actor, accountIds, currencies, categoryIds);
    }

    public static async Task BulkLoadAsync(DataDirectory directory, SeedData seed, int entryCount)
    {
        var random = new Random(7);
        var firstDay = new DateOnly(2010, 1, 1);
        await using var connection = new SqliteConnection($"Data Source={directory.DatabaseFile}");
        await connection.OpenAsync();
        var transaction = connection.BeginTransaction();
        var insertEntry = Command(connection,
            "insert into entry (id, household_id, booked_on, payee, revision, created_by, created_at, updated_at, search_rowid) values ($id, $household, $day, $payee, 1, $user, 0, 0, $search)",
            "$id", "$household", "$day", "$payee", "$user", "$search");
        var insertSearch = Command(connection,
            "insert into entry_search (rowid, household, payee, memo, tags, amounts) values ($rowid, $household, $payee, '', '', $amounts)",
            "$rowid", "$household", "$payee", "$amounts");
        var household = $"h{Convert.ToHexStringLower(Bytes(seed.HouseholdId))}";
        var entriesPerDay = new Dictionary<DateOnly, long>();
        var insertPosting = Command(connection,
            "insert into posting (id, entry_id, household_id, booked_on, kind, account_id, category_id, minor_units, currency) values ($id, $entry, $household, $day, $kind, $account, $category, $units, $currency)",
            "$id", "$entry", "$household", "$day", "$kind", "$account", "$category", "$units", "$currency");

        for (var index = 0; index < entryCount; index++)
        {
            var accountIndex = random.Next(seed.AccountIds.Length);
            var payee = Payees[random.Next(Payees.Length)];
            var date = firstDay.AddDays(random.Next(16 * 365));
            var day = date.ToString("yyyy-MM-dd");
            var units = payee == "Salary" ? random.Next(5_000_000, 50_000_000) : -random.Next(100, 5_000_000);
            var entryId = Bytes(Guid.CreateVersion7());
            var sequence = entriesPerDay[date] = entriesPerDay.GetValueOrDefault(date) + 1;
            var searchRowid = ((long)date.DayNumber << 24) + sequence;
            var payeeText = $"{payee} {random.Next(1, 999)}";
            var magnitude = Math.Abs(units);

            Run(insertEntry, transaction, entryId, Bytes(seed.HouseholdId), day, payeeText, Bytes(seed.UserId), searchRowid);
            Run(insertSearch, transaction, searchRowid, household, payeeText, $"{magnitude / 100}.{magnitude % 100:D2}");
            Run(insertPosting, transaction, Bytes(Guid.CreateVersion7()), entryId, Bytes(seed.HouseholdId), day, "account",
                Bytes(seed.AccountIds[accountIndex]), DBNull.Value, (long)units, seed.Currencies[accountIndex]);
            Run(insertPosting, transaction, Bytes(Guid.CreateVersion7()), entryId, Bytes(seed.HouseholdId), day, "category",
                DBNull.Value, Bytes(seed.CategoryIds[random.Next(seed.CategoryIds.Length)]), -(long)units, seed.Currencies[accountIndex]);

            if ((index + 1) % 50_000 == 0)
            {
                transaction.Commit();
                transaction = connection.BeginTransaction();
            }
        }

        transaction.Commit();
        using var analyze = connection.CreateCommand();
        analyze.CommandText = "analyze; pragma wal_checkpoint(truncate);";
        analyze.ExecuteNonQuery();
    }

    public static byte[] Statement(int rows, int randomSeed)
    {
        var random = new Random(randomSeed);
        var text = new StringBuilder("Txn Date,Narration,Ref No,Withdrawal,Deposit,Balance\n");
        for (var index = 0; index < rows; index++)
        {
            var day = new DateOnly(2026, 1, 1).AddDays(index * 365 / rows);
            var payee = Payees[random.Next(Payees.Length)];
            var amount = $"{random.Next(1, 50_000)}.{random.Next(100):D2}";
            text.Append(CultureInfo.InvariantCulture, $"{day:dd/MM/yyyy},UPI/{payee}/{random.Next(1_000_000)},,");
            text.Append(payee == "Salary" ? $",{amount}" : $"{amount},").Append(",0.00\n");
        }

        return Encoding.UTF8.GetBytes(text.ToString());
    }

    public static byte[] Ofx(int transactions)
    {
        var random = new Random(13);
        var text = new StringBuilder("OFXHEADER:100\nDATA:OFXSGML\nVERSION:102\n\n<OFX>\n<BANKMSGSRSV1>\n<STMTTRNRS>\n<STMTRS>\n<CURDEF>INR\n<BANKTRANLIST>\n");
        for (var index = 0; index < transactions; index++)
        {
            var day = new DateOnly(2026, 1, 1).AddDays(index * 365 / transactions);
            var payee = Payees[random.Next(Payees.Length)];
            var amount = $"{random.Next(1, 50_000)}.{random.Next(100):D2}";
            text.Append(CultureInfo.InvariantCulture, $"<STMTTRN>\n<TRNTYPE>DEBIT\n<DTPOSTED>{day:yyyyMMdd}\n<TRNAMT>-{amount}\n<FITID>OFX{index:D8}\n<NAME>{payee}\n</STMTTRN>\n");
        }

        text.Append("</BANKTRANLIST>\n</STMTRS>\n</STMTTRNRS>\n</BANKMSGSRSV1>\n</OFX>\n");
        return Encoding.UTF8.GetBytes(text.ToString());
    }

    public static async Task<TrueUp> ImportAsync(IImportStore imports, SeedData seed, byte[] content, BatchSource source)
    {
        var now = DateTimeOffset.UtcNow;
        var sha256 = Convert.ToHexStringLower(SHA256.HashData(content));
        var statement = FormatLibrary.Shipped.Read(content);
        await imports.SaveFileAsync(new EvidenceFile(seed.HouseholdId, sha256, "statement", statement.Format, content.Length, seed.UserId, now), content, CancellationToken.None);
        var rupees = Currencies.Find("INR");
        var mapping = statement is StatementTable { Spec: null } table ? MappingGuess.From(table.Rows)! : null;
        var lines = mapping is null ? statement.Lines(rupees) : ((StatementTable)statement).Lines(mapping, rupees);
        var fingerprints = source == BatchSource.Alert ? lines.Select((_, index) => (string?)$"alert:{index}").ToList() : Fingerprints.Of(lines);
        var batch = new ImportBatch(Guid.CreateVersion7(now), seed.HouseholdId, seed.AccountIds[0], sha256, "statement", statement.Spec?.Parser ?? MappedStatement.Parser,
            mapping, statement.Rows[0], null, seed.UserId, now, lines.Count, 0, 0, 0, 0, source);
        var rows = lines.Select((line, index) => new ImportRow(Guid.CreateVersion7(now), batch.Id, seed.HouseholdId, seed.AccountIds[0], line.LineNumber,
            line.Cells, fingerprints[index], line.BookedOn, line.MinorUnits, "INR", line.Payee, line.Memo, line.Reference,
            line.Problem is null ? ImportRowStatus.Pending : ImportRowStatus.Unreadable, line.Problem, null)).ToList();
        await imports.CreateBatchAsync(batch, rows, null, seed.Actor, CancellationToken.None);
        return await imports.TrueUpAsync(batch.Id, CancellationToken.None);
    }

    public static Entry Expense(SeedData seed, int index)
    {
        var now = DateTimeOffset.UtcNow;
        Posting[] postings =
        [
            new(Guid.CreateVersion7(now), PostingKind.Account, seed.AccountIds[0], null, -(1000 + index), "INR"),
            new(Guid.CreateVersion7(now), PostingKind.Category, null, seed.CategoryIds[0], 1000 + index, "INR"),
        ];
        return new Entry(Guid.CreateVersion7(now), seed.HouseholdId, new DateOnly(2026, 12, 18), "Bench", null, 1, seed.UserId, now, now, postings, []);
    }

    private static SqliteCommand Command(SqliteConnection connection, string sql, params string[] names)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var name in names)
        {
            command.Parameters.Add(new SqliteParameter(name, null));
        }

        return command;
    }

    private static void Run(SqliteCommand command, SqliteTransaction transaction, params object[] values)
    {
        command.Transaction = transaction;
        for (var index = 0; index < values.Length; index++)
        {
            command.Parameters[index].Value = values[index];
        }

        command.ExecuteNonQuery();
    }

    private static byte[] Bytes(Guid id) => id.ToByteArray(bigEndian: true);
}

internal sealed record Measurement(string Name, double? Cold, double Warm, double? ColdBudget, double WarmBudget, string WarmLabel)
{
    public bool WithinBudget => (Cold is null || ColdBudget is null || Cold <= ColdBudget) && Warm <= WarmBudget;

    public override string ToString()
    {
        var cold = Cold is { } value ? value.ToString("F2") : "n/a";
        var budget = ColdBudget is { } coldBudget ? $"{coldBudget} / {WarmLabel} {WarmBudget}" : $"{WarmLabel} {WarmBudget}";
        return $"{Name,-40} {cold,9} {Warm,9:F2} {budget,16}  {(WithinBudget ? "ok" : "OVER BUDGET")}";
    }
}

internal static partial class Measure
{
    private const int DontNeed = 4;
    private const int WarmRuns = 9;
    private const int ColdRuns = 5;

    public static async Task<Measurement> ReadAsync<T>(string name, DataDirectory directory, double coldBudget, double warmBudget, Func<Task<T>> read)
    {
        await read();
        var coldRuns = new List<double>();
        for (var run = 0; run < ColdRuns && EvictFromPageCache(directory); run++)
        {
            coldRuns.Add(await TimeAsync(read));
        }

        var cold = coldRuns.Count == 0 ? (double?)null : coldRuns.Order().ElementAt(coldRuns.Count / 2);
        var warm = new List<double>();
        for (var run = 0; run < WarmRuns; run++)
        {
            warm.Add(await TimeAsync(read));
        }

        return new Measurement(name, cold, warm.Order().ElementAt(WarmRuns / 2), coldBudget, warmBudget, "warm");
    }

    public static async Task<Measurement> OnceAsync<T>(string name, double budget, Func<Task<T>> work) =>
        new(name, null, await TimeAsync(work), null, budget, "once");

    public static async Task<Measurement> WritesAsync(string name, double budget, int count, Func<int, Task<EntryWriteOutcome>> write)
    {
        var times = new List<double>();
        for (var index = 0; index < count; index++)
        {
            times.Add(await TimeAsync(() => write(index)));
        }

        return new Measurement(name, null, times.Order().ElementAt((int)(count * 0.95)), null, budget, "p95");
    }

    private static async Task<double> TimeAsync<T>(Func<Task<T>> action)
    {
        var watch = Stopwatch.StartNew();
        await action();
        return watch.Elapsed.TotalMilliseconds;
    }

    private static bool EvictFromPageCache(DataDirectory directory)
    {
        if (!OperatingSystem.IsLinux())
        {
            return false;
        }

        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { directory.DatabaseFile, directory.DatabaseFile + "-wal", directory.DatabaseFile + "-shm" }.Where(File.Exists))
        {
            using var handle = File.OpenHandle(file, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
            RandomAccess.FlushToDisk(handle);
            if (Fadvise((int)handle.DangerousGetHandle(), 0, 0, DontNeed) != 0)
            {
                return false;
            }
        }

        return true;
    }

    [LibraryImport("libc", EntryPoint = "posix_fadvise")]
    private static partial int Fadvise(int fileDescriptor, long offset, long length, int advice);
}
