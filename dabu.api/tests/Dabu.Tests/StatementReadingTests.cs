using System.Text;
using Dabu.Core.Imports;
using Dabu.Core.Imports.Formats;
using Dabu.Core.Money;
using Dabu.Tests.Support;

namespace Dabu.Tests;

public sealed class StatementReadingTests
{
    private static readonly Currency Rupees = Currencies.Find("INR");

    [Fact]
    public void CsvKeepsQuotedDelimitersQuotesAndLineBreaks()
    {
        var csv = "Date,Narration,Amount\r\n01/12/2026,\"Rent, December\",-25000.00\r\n02/12/2026,\"Said \"\"thanks\"\"\nsecond line\",150.00\r\n";

        var rows = FormatLibrary.Shipped.Read(Encoding.UTF8.GetBytes(csv)).Rows;

        Assert.Equal(3, rows.Count);
        Assert.Equal(["01/12/2026", "Rent, December", "-25000.00"], rows[1]);
        Assert.Equal("Said \"thanks\"\nsecond line", rows[2][1]);
    }

    [Fact]
    public void CsvFindsTheSemicolonDelimiterAndReadsLatin1()
    {
        var bytes = Encoding.Latin1.GetBytes("Datum;Empfänger;Betrag\n01.12.2026;Café Müller;-4,50\n02.12.2026;Bäckerei;-2,10\n");

        var rows = FormatLibrary.Shipped.Read(bytes).Rows;

        Assert.Equal(["01.12.2026", "Café Müller", "-4,50"], rows[1]);
    }

    [Fact]
    public void CsvIgnoresTheByteOrderMark()
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("Date,Amount\n2026-12-01,5\n")).ToArray();

        Assert.Equal("Date", FormatLibrary.Shipped.Read(bytes).Rows[0][0]);
    }

    [Fact]
    public void XlsxReadsSharedStringsDatesNumbersAndGaps()
    {
        var workbook = Workbooks.Create(
            """
            <row r="1"><c r="A1" t="s"><v>0</v></c><c r="B1" t="s"><v>1</v></c><c r="D1" t="s"><v>2</v></c></row>
            <row r="3"><c r="A3" s="1"><v>46357</v></c><c r="B3" t="inlineStr"><is><t>Grocer</t></is></c><c r="D3" s="2"><v>-1234.5600000000001</v></c></row>
            """,
            "<si><t>Date</t></si><si><r><t>Narr</t></r><r><t>ation</t></r></si><si><t>Amount</t></si>");

        var table = FormatLibrary.Shipped.Read(workbook);

        Assert.Equal(FileFormat.Xlsx, table.Format);
        Assert.Equal(["Date", "Narration", "", "Amount"], table.Rows[0]);
        Assert.Empty(table.Rows[1]);
        Assert.Equal(["2026-12-01", "Grocer", "", "-1234.56"], table.Rows[2]);
    }

    [Fact]
    public void XlsxFollowsTheWorkbookToItsFirstSheet()
    {
        var workbook = Workbooks.Create("""<row r="1"><c r="A1" t="inlineStr"><is><t>Here</t></is></c></row>""", "", "worksheets/statement.xml");

        Assert.Equal("Here", FormatLibrary.Shipped.Read(workbook).Rows[0][0]);
    }

    [Theory]
    [InlineData(new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0, 0 }, "save it as .xlsx")]
    [InlineData(new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D }, "This PDF could not be read")]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0, 0 }, "not a statement file")]
    [InlineData(new byte[] { 0x50, 0x4B, 0x03, 0x04, 1, 2, 3 }, "damaged")]
    public void FilesDabuCannotReadAreRefusedWithAReason(byte[] content, string reason)
    {
        var refusal = Assert.Throws<UnreadableStatementException>(() => FormatLibrary.Shipped.Read(content));

        Assert.Contains(reason, refusal.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("1,23,456.78", false, "INR", 12345678)]
    [InlineData("-25,000.00", false, "INR", -2500000)]
    [InlineData("₹ 1,200.50", false, "INR", 120050)]
    [InlineData("(450.00)", false, "INR", -45000)]
    [InlineData("1,234.00 Dr", false, "INR", -123400)]
    [InlineData("1,234.00 CR", false, "INR", 123400)]
    [InlineData("99.00-", false, "INR", -9900)]
    [InlineData("1.234,56", true, "EUR", 123456)]
    [InlineData("-4,5", true, "EUR", -450)]
    [InlineData("1 234,56 €", true, "EUR", 123456)]
    [InlineData("1'234.50", false, "CHF", 123450)]
    [InlineData("1,500", false, "JPY", 1500)]
    [InlineData("12.345", false, "KWD", 12345)]
    [InlineData("12.500", false, "INR", 1250)]
    [InlineData("1234", false, "INR", 123400)]
    public void AmountsInBankFormatsBecomeExactMinorUnits(string text, bool decimalComma, string currency, long expected)
    {
        Assert.True(AmountText.TryParse(text, decimalComma, Currencies.Find(currency), out var minorUnits));
        Assert.Equal(expected, minorUnits);
    }

    [Theory]
    [InlineData("12.345", "INR")]
    [InlineData("1.5", "JPY")]
    [InlineData("12/12/2026", "INR")]
    [InlineData("", "INR")]
    [InlineData("-", "INR")]
    public void TextThatIsNotAnAmountIsRefused(string text, string currency)
    {
        Assert.False(AmountText.TryParse(text, false, Currencies.Find(currency), out _));
    }

    [Theory]
    [InlineData("31/12/2026", DateOrder.DayMonthYear, "2026-12-31")]
    [InlineData("01/02/2026", DateOrder.DayMonthYear, "2026-02-01")]
    [InlineData("01/02/2026", DateOrder.MonthDayYear, "2026-01-02")]
    [InlineData("2026/02/01", DateOrder.DayMonthYear, "2026-02-01")]
    [InlineData("1-2-26", DateOrder.DayMonthYear, "2026-02-01")]
    [InlineData("12-Mar-2026", DateOrder.MonthDayYear, "2026-03-12")]
    [InlineData("12 Sept 2026", DateOrder.DayMonthYear, "2026-09-12")]
    [InlineData("Mar 12, 2026", DateOrder.DayMonthYear, "2026-03-12")]
    [InlineData("01.12.2026", DateOrder.DayMonthYear, "2026-12-01")]
    [InlineData("2026-12-01", DateOrder.MonthDayYear, "2026-12-01")]
    [InlineData("05/12/2026 14:22:01", DateOrder.DayMonthYear, "2026-12-05")]
    [InlineData("2026-12-05T09:00:00", DateOrder.DayMonthYear, "2026-12-05")]
    public void DatesFollowTheStatementsOrder(string text, DateOrder order, string expected)
    {
        Assert.True(DateText.TryParse(text, order, out var date));
        Assert.Equal(DateOnly.Parse(expected), date);
    }

    [Theory]
    [InlineData("31/02/2026")]
    [InlineData("13/13/2026")]
    [InlineData("Opening balance")]
    [InlineData("")]
    public void ImpossibleDatesAreRefused(string text)
    {
        Assert.False(DateText.TryParse(text, DateOrder.DayMonthYear, out _));
    }

    [Fact]
    public void TheGuessFindsTheHeaderBelowABankPreamble()
    {
        var rows = Rows(
            "Example Bank Ltd",
            "Statement for account XXXX1234",
            "",
            "Txn Date,Value Date,Narration,Chq./Ref.No.,Withdrawal Amt.,Deposit Amt.,Closing Balance",
            "13/12/2026,13/12/2026,UPI-GROCER,000123,450.00,,10550.00",
            "14/12/2026,14/12/2026,SALARY DEC,000124,,90000.00,100550.00");

        var guess = MappingGuess.From(rows);

        Assert.Equal(new ColumnMapping(4, 0, DateOrder.DayMonthYear, null, 4, 5, false, false, 2, null, 3), guess);
    }

    [Fact]
    public void TheGuessNoticesDecimalCommasAndMonthFirstDates()
    {
        var rows = FormatLibrary.Shipped.Read("Date;Description;Amount\n12/13/2026;Shop;-4,50\n12/14/2026;Pay;1200,00\n"u8).Rows;

        var guess = MappingGuess.From(rows)!;

        Assert.Equal(DateOrder.MonthDayYear, guess.DateOrder);
        Assert.True(guess.DecimalComma);
        Assert.Equal(2, guess.AmountColumn);
    }

    [Fact]
    public void MappedRowsSkipNoiseAndExplainWhatTheyCouldNotRead()
    {
        var rows = Rows(
            "Date,Details,Out,In",
            "01/12/2026,Rent,25000.00,",
            "02/12/2026,Refund,,120.50",
            "31/02/2026,Typo,10.00,",
            "03/12/2026,Both,5.00,5.00",
            ",,,",
            "Closing balance,,,",
            "04/12/2026,Zero,0.00,");
        var mapping = new ColumnMapping(1, 0, DateOrder.DayMonthYear, null, 2, 3, false, false, 1, null, null);

        var lines = MappedStatement.Read(rows, mapping, Rupees);

        Assert.Equal([2, 3, 4, 5, 8], lines.Select(line => line.LineNumber));
        Assert.Equal(-2500000, lines[0].MinorUnits);
        Assert.Equal(12050, lines[1].MinorUnits);
        Assert.Equal("\"31/02/2026\" is not a date in day-month-year order.", lines[2].Problem);
        Assert.Equal("Both money out and money in have an amount.", lines[3].Problem);
        Assert.Equal("The amount is zero, so there is nothing to record.", lines[4].Problem);
    }

    [Fact]
    public void CardStatementsCanFlipTheSign()
    {
        var mapping = new ColumnMapping(0, 0, DateOrder.DayMonthYear, 2, null, null, true, false, 1, null, null);

        var lines = MappedStatement.Read(Rows("01/12/2026,Fuel,1500.00"), mapping, Rupees);

        Assert.Equal(-150000, lines.Single().MinorUnits);
    }

    [Fact]
    public void IdenticalRowsGetDistinctFingerprintsThatRepeatOnTheNextExport()
    {
        var mapping = new ColumnMapping(0, 0, DateOrder.DayMonthYear, 2, null, null, false, false, 1, null, null);
        var first = MappedStatement.Read(Rows("01/12/2026,Tea,-20.00", "01/12/2026,Tea,-20.00", "02/12/2026,Bus, -15.00"), mapping, Rupees);
        var overlapping = MappedStatement.Read(Rows("01/12/2026,TEA,-20.00", "01/12/2026,Tea,-20.00", "03/12/2026,Rent,-9000.00"), mapping, Rupees);

        var firstPrints = Fingerprints.Of(first);
        var overlappingPrints = Fingerprints.Of(overlapping);

        Assert.Equal(3, firstPrints.Distinct().Count());
        Assert.Equal(firstPrints.Take(2), overlappingPrints.Take(2));
        Assert.DoesNotContain(overlappingPrints[2], firstPrints);
    }

    [Fact]
    public void BankReferencesBeatTheRowHash()
    {
        var mapping = new ColumnMapping(0, 0, DateOrder.DayMonthYear, 2, null, null, false, false, 1, null, 3);
        var lines = MappedStatement.Read(Rows("01/12/2026,Tea,-20.00,REF-1", "05/12/2026,Tea (corrected),-20.00,REF-1"), mapping, Rupees);

        var prints = Fingerprints.Of(lines);

        Assert.Equal(["ref:REF-1#1", "ref:REF-1#2"], prints);
    }

    [Fact]
    public void AMappingThatPointsOutsideTheFileIsRefused()
    {
        var mapping = new ColumnMapping(1, 0, DateOrder.DayMonthYear, 7, null, null, false, false, 1, null, null);

        Assert.Equal("One of the chosen columns is not in the file.", mapping.Problem(3));
        Assert.Equal("Each column can have only one meaning.", (mapping with { AmountColumn = 1 }).Problem(3));
        Assert.Null((mapping with { AmountColumn = 2 }).Problem(3));
    }

    private static List<string[]> Rows(params string[] lines) => lines.Select(line => line.Split(',')).ToList();
}
