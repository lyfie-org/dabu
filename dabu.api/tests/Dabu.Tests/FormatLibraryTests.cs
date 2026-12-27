using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dabu.Core.Imports;
using Dabu.Core.Imports.Formats;
using Dabu.Core.Money;
using Dabu.Tests.Support;

namespace Dabu.Tests;

public sealed class FormatLibraryTests
{
    private static readonly JsonSerializerOptions GoldenJson = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static TheoryData<string, string> FixturesAndCultures()
    {
        var data = new TheoryData<string, string>();
        foreach (var fixture in FormatFixtures.Files().Where(file => !IsAlert(file)))
        {
            foreach (var culture in new[] { "en-IN", "de-DE" })
            {
                data.Add(Path.GetRelativePath(FormatFixtures.Folder, fixture), culture);
            }
        }

        return data;
    }

    public static TheoryData<string> AlertFixtures() =>
        new(FormatFixtures.Files().Where(IsAlert).Select(file => Path.GetRelativePath(FormatFixtures.Folder, file)));

    [Theory]
    [MemberData(nameof(AlertFixtures))]
    public void AlertFixtureReadsAsItsGoldenOutput(string fixture)
    {
        var path = Path.Combine(FormatFixtures.Folder, fixture);
        var expectedPath = FormatFixtures.ExpectedFor(path);
        var mail = AlertMail.Read(File.ReadAllBytes(path));

        var reading = FormatLibrary.Shipped.ReadAlert(mail);
        var actual = reading is null
            ? new AlertGolden(null, null, null, null, null, null, null)
            : new AlertGolden(
                reading.Spec.Id,
                reading.Spec.Parser,
                reading.AccountHint,
                reading.BookedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                reading.Amount.ToString(CultureInfo.InvariantCulture),
                reading.Payee,
                reading.Reference);
        var json = JsonSerializer.Serialize(actual, GoldenJson) + "\n";
        if (Environment.GetEnvironmentVariable("DABU_UPDATE_GOLDENS") == "1")
        {
            File.WriteAllText(expectedPath, json);
        }

        Assert.True(FormatLibrary.Shipped.KnowsSender(mail.From));
        Assert.True(reading is null || reading.Spec.Id == fixture.Split(Path.DirectorySeparatorChar)[0]);
        Assert.Equal(File.ReadAllText(expectedPath).ReplaceLineEndings("\n"), json);
    }

    [Fact]
    public void EveryFormatFolderShipsWithTheApp()
    {
        var folders = FormatFixtures.FormatFolders().Select(Path.GetFileName).ToList();

        Assert.Equal(folders, FormatLibrary.Shipped.Formats.Select(format => format.Id));
        Assert.True(folders.Count >= 15);
    }

    [Fact]
    public void EveryFormatHasFixturesWithGoldenOutput()
    {
        foreach (var folder in FormatFixtures.FormatFolders())
        {
            var fixtures = FormatFixtures.Files().Where(file => file.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.Ordinal)).ToList();
            Assert.True(fixtures.Count > 0, $"{Path.GetFileName(folder)} has no fixtures.");
            Assert.All(fixtures, fixture => Assert.True(File.Exists(FormatFixtures.ExpectedFor(fixture)), $"{fixture} has no golden output."));
        }
    }

    [Theory]
    [MemberData(nameof(FixturesAndCultures))]
    public void FixtureReadsAsItsGoldenOutputWhateverTheServerCulture(string fixture, string culture)
    {
        var path = Path.Combine(FormatFixtures.Folder, fixture);
        var expectedPath = FormatFixtures.ExpectedFor(path);
        var expected = JsonSerializer.Deserialize<Golden>(File.ReadAllText(expectedPath), GoldenJson)!;
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            var actual = Read(path, expected.Currency, expected.Password);
            var json = JsonSerializer.Serialize(actual, GoldenJson) + "\n";
            if (Environment.GetEnvironmentVariable("DABU_UPDATE_GOLDENS") == "1")
            {
                File.WriteAllText(expectedPath, json);
            }

            Assert.Equal(fixture.Split(Path.DirectorySeparatorChar)[0], actual.Format);
            Assert.Equal(File.ReadAllText(expectedPath).ReplaceLineEndings("\n"), json);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void EachTableOrPdfFixtureMatchesOnlyItsOwnFormat()
    {
        foreach (var fixture in FormatFixtures.Files().Where(file => !IsAlert(file)))
        {
            var password = JsonSerializer.Deserialize<Golden>(File.ReadAllText(FormatFixtures.ExpectedFor(fixture)), GoldenJson)!.Password;
            if (FormatLibrary.Shipped.Read(File.ReadAllBytes(fixture), password) is not StatementTable table)
            {
                continue;
            }

            var matching = FormatLibrary.Shipped.Formats
                .Where(format => format.File == table.Spec!.File && table.Rows.Take(30).Any(row => format.Table!.FirstColumnOfHeader(row) is not null))
                .Select(format => format.Id)
                .ToList();
            Assert.Equal([table.Spec!.Id], matching);
        }
    }

    [Fact]
    public void ATableInAnUnknownLayoutIsNotRecognised()
    {
        var statement = FormatLibrary.Shipped.Read("When,What,How much\n01/04/2026,Tea,-20.00\n"u8);

        Assert.Null(statement.Spec);
        Assert.Null(((StatementTable)statement).Mapping);
    }

    [Fact]
    public void AFormatWithMistakesIsRefusedWithTheReason()
    {
        var json = """
            {
              "schema": 1, "id": "Bad Id", "version": 1, "name": "Broken", "file": "table",
              "locale": { "dateOrder": "DayMonthYear", "decimalSeparator": "." },
              "table": { "header": ["Date", "Text"], "columns": { "date": "Date", "payee": "Text", "amount": "Value" }, "spendingIsPositive": false }
            }
            """;

        var problems = FormatLibrary.Parse(json).Problems().ToList();

        Assert.Contains("id must be lowercase letters, digits and single hyphens", problems);
        Assert.Contains("table.columns names \"Value\", which is not in table.header", problems);
        Assert.Throws<InvalidDataException>(() => new FormatLibrary([FormatLibrary.Parse(json)]));
    }

    [Fact]
    public void AFormatFromANewerSchemaOrWithUnknownFieldsIsRefused()
    {
        var newer = """{ "schema": 2, "id": "later", "version": 1, "name": "Later", "file": "ofx" }""";
        var unknown = """{ "schema": 1, "id": "later", "version": 1, "name": "Later", "file": "ofx", "colour": "red" }""";

        Assert.Contains("schema 2 is not supported", FormatLibrary.Parse(newer).Problems().Single(), StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => FormatLibrary.Parse(unknown));
    }

    private static Golden Read(string path, string currencyCode, string? password)
    {
        var statement = FormatLibrary.Shipped.Read(File.ReadAllBytes(path), password);
        var currency = Currencies.Find(currencyCode);
        if (statement.Currency is { } fileCurrency)
        {
            Assert.Equal(currencyCode, fileCurrency);
        }

        var lines = statement.Lines(currency);
        var fingerprints = Fingerprints.Of(lines);
        var period = statement.Period(lines, currency);
        return new Golden(
            statement.Spec!.Id,
            statement.Spec.Parser,
            currencyCode,
            password,
            statement.Header,
            period is null
                ? null
                : new GoldenPeriod(
                    period.From?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    period.To.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    period.Opening is { } opening ? MinorUnits.Format(opening, currency) : null,
                    MinorUnits.Format(period.Closing, currency)),
            lines.Select((line, index) => new GoldenLine(
                    line.LineNumber,
                    line.BookedOn?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    line.MinorUnits is { } minorUnits ? MinorUnits.Format(minorUnits, currency) : null,
                    line.Payee,
                    line.Memo,
                    line.Reference,
                    fingerprints[index],
                    line.Problem,
                    line.Balance is { } balance ? MinorUnits.Format(balance, currency) : null))
                .ToList());
    }

    private sealed record Golden(
        string Format,
        string Parser,
        string Currency,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Password,
        IReadOnlyList<string> Header,
        GoldenPeriod? Period,
        IReadOnlyList<GoldenLine> Lines);

    private static bool IsAlert(string file) => file.EndsWith(".eml", StringComparison.Ordinal);

    private sealed record AlertGolden(string? Format, string? Parser, string? Account, string? Date, string? Amount, string? Payee, string? Reference);

    private sealed record GoldenPeriod(string? From, string To, string? Opening, string Closing);

    private sealed record GoldenLine(
        int Line,
        string? Date,
        string? Amount,
        string? Payee,
        string? Memo,
        string? Reference,
        string? Fingerprint,
        string? Problem,
        string? Balance);
}
