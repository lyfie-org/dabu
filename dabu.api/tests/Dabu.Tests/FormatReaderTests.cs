using System.Globalization;
using System.Text;
using Dabu.Core.Imports;
using Dabu.Core.Imports.Formats;
using Dabu.Core.Money;

namespace Dabu.Tests;

public sealed class FormatReaderTests
{
    private const string CamtStart = """<?xml version="1.0"?>""";

    [Fact]
    public void XmlThatDeclaresADocumentTypeIsRefused()
    {
        var hostile = CamtStart + """
            <!DOCTYPE Document [<!ENTITY lol "lol"><!ENTITY lol2 "&lol;&lol;&lol;&lol;">]>
            <Document xmlns="urn:iso:std:iso:20022:tech:xsd:camt.053.001.02"><BkToCstmrStmt><Stmt><Ntry>&lol2;</Ntry></Stmt></BkToCstmrStmt></Document>
            """;

        var refusal = Assert.Throws<UnreadableStatementException>(() => Read(hostile));

        Assert.Contains("not valid XML", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ACamtFileWithTwoAccountsIsRefused()
    {
        var camt = CamtStart + """
            <Document xmlns="urn:iso:std:iso:20022:tech:xsd:camt.053.001.02"><BkToCstmrStmt>
            <Stmt><Acct><Id><IBAN>NL00EXMP0000000001</IBAN></Id></Acct></Stmt>
            <Stmt><Acct><Id><IBAN>NL00EXMP0000000002</IBAN></Id></Acct></Stmt>
            </BkToCstmrStmt></Document>
            """;

        var refusal = Assert.Throws<UnreadableStatementException>(() => Read(camt));

        Assert.Contains("more than one account", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnMt940FileWithTwoAccountsIsRefused()
    {
        var mt940 = ":20:A\n:25:111/1\n:60F:C260331EUR0,00\n:61:2604010401C1,00NTRFNONREF\n:20:B\n:25:222/2\n:60F:C260331EUR0,00\n";

        var refusal = Assert.Throws<UnreadableStatementException>(() => Read(mt940));

        Assert.Contains("more than one account", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AQifFileWithOnlyInvestmentsIsRefused()
    {
        var refusal = Assert.Throws<UnreadableStatementException>(() => Read("!Type:Invst\nD4/1/26\nNBuy\nT100.00\n^\n"));

        Assert.Contains("no bank, cash or card transactions", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnOfxFileWithoutTransactionsIsRefused()
    {
        var refusal = Assert.Throws<UnreadableStatementException>(() => Read("OFXHEADER:100\n<OFX><CURDEF>USD</OFX>"));

        Assert.Contains("no transactions", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnMt940ReversalOfADebitIsMoneyIn()
    {
        var mt940 = ":20:A\n:25:111/1\n:60F:C260331EUR0,00\n:61:2604150415RD64,00NRTINONREF//B1\n:86:Returned debit\n:61:2604160416D10,5NMSCNONREF\n";

        var lines = Read(mt940).Lines(Currencies.Find("EUR"));

        Assert.Equal(["64.00", "-10.50"], lines.Select(line => MinorUnits.Format(line.MinorUnits!.Value, Currencies.Find("EUR"))));
        Assert.Equal(["B1", null], lines.Select(line => line.Reference));
    }

    [Fact]
    public void AnAmountWithMoreDecimalsThanTheCurrencyAllowsIsUnreadable()
    {
        var ofx = "OFXHEADER:100\n<OFX><CURDEF>JPY<STMTTRN><DTPOSTED>20260401<TRNAMT>-120.50<FITID>1</STMTTRN></OFX>";

        var line = Assert.Single(Read(ofx).Lines(Currencies.Find("JPY")));

        Assert.Equal("-120.50 has more decimal places than JPY allows.", line.Problem);
    }

    [Theory]
    [InlineData("DR", "-450.00", null)]
    [InlineData("Cr.", "450.00", null)]
    [InlineData("debit", "-450.00", null)]
    [InlineData("", null, "The column that says Dr or Cr is empty.")]
    [InlineData("X", null, "\"X\" does not say whether money went out (Dr) or came in (Cr).")]
    public void ADrOrCrColumnGivesTheAmountItsSign(string direction, string? amount, string? problem)
    {
        var mapping = new ColumnMapping(0, 0, DateOrder.DayMonthYear, 2, null, null, false, false, 1, null, null, 3);
        var rupees = Currencies.Find("INR");

        var line = Assert.Single(MappedStatement.Read([["01/04/2026", "Pharmacy", "450.00", direction]], mapping, rupees));

        Assert.Equal(amount, line.MinorUnits is { } minorUnits ? MinorUnits.Format(minorUnits, rupees) : null);
        Assert.Equal(problem, line.Problem);
    }

    [Fact]
    public void ADrOrCrColumnNeedsASingleAmountColumn()
    {
        var mapping = new ColumnMapping(0, 0, DateOrder.DayMonthYear, null, 2, 3, false, false, 1, null, null, 4);

        Assert.Equal("A column that says Dr or Cr goes with a single amount column.", mapping.Problem(5));
    }

    [Theory]
    [InlineData("-", null)]
    [InlineData("0000000000000000", null)]
    [InlineData(" 000045 ", "000045")]
    [InlineData("UPI-610111111111", "UPI-610111111111")]
    public void PlaceholderReferencesAreNotUsedToRecogniseRows(string text, string? reference)
    {
        Assert.Equal(reference, MappedStatement.CleanReference(text));
    }

    [Theory]
    [InlineData("1.234,56", ',', "1234.56")]
    [InlineData("1,234.56", '.', "1234.56")]
    [InlineData("1,23,456.50", '.', "123456.50")]
    [InlineData("-7,80", ',', "-7.80")]
    public void NumbersFollowTheFormatsSeparatorWhateverTheServerCulture(string text, char separator, string expected)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(separator == ',' ? "en-US" : "de-DE");
        try
        {
            Assert.True(LocaleNumber.TryParse(text, separator, out var number));
            Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), number);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData("12a")]
    [InlineData("")]
    [InlineData("1234567890123456")]
    public void TextThatIsNotANumberIsRefused(string text)
    {
        Assert.False(LocaleNumber.TryParse(text, '.', out _));
    }

    [Fact]
    public void AScrambledCellKeepsItsShapeAndCommonWords()
    {
        const string cell = "UPI/GROCER@okexample/12,450.00 INR";

        var scrambled = Redaction.Scramble(cell);

        Assert.Equal(cell.Length, scrambled.Length);
        Assert.StartsWith("UPI/", scrambled, StringComparison.Ordinal);
        Assert.EndsWith(" INR", scrambled, StringComparison.Ordinal);
        Assert.NotEqual("GROCER", scrambled[4..10]);
        Assert.All(Enumerable.Range(0, cell.Length), index =>
        {
            Assert.Equal(char.IsAsciiDigit(cell[index]), char.IsAsciiDigit(scrambled[index]));
            Assert.Equal(char.IsUpper(cell[index]), char.IsUpper(scrambled[index]));
            if (!char.IsLetterOrDigit(cell[index]))
            {
                Assert.Equal(cell[index], scrambled[index]);
            }
        });
        Assert.NotEqual('0', scrambled[21]);
    }

    [Fact]
    public void AScrambledCopyKeepsTheHeaderAndDates()
    {
        string[][] rows = [["Account 0012345678 of Asha"], ["Date", "Narration", "Amount"], ["01/04/2026", "Rent, April", "-25000.00"]];

        var csv = Redaction.ToCsv(rows, 1).Split("\r\n");

        Assert.Equal("Date,Narration,Amount", csv[1]);
        Assert.StartsWith("01/04/2026,\"", csv[2], StringComparison.Ordinal);
        Assert.DoesNotContain("Asha", csv[0], StringComparison.Ordinal);
        Assert.DoesNotContain("12345678", csv[0], StringComparison.Ordinal);
        Assert.DoesNotContain("Rent", csv[2], StringComparison.Ordinal);
    }

    private static StatementFile Read(string text) => FormatLibrary.Shipped.Read(Encoding.UTF8.GetBytes(text));
}
