using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Dabu.Core.Imports.Formats;

namespace Dabu.Core.Imports;

public static partial class OfxReader
{
    private static readonly string[] Header = ["Type", "Posted", "Amount", "FITID", "Name", "Memo"];

    public static bool Recognises(string text)
    {
        var start = text[..Math.Min(text.Length, 4096)];
        return start.Contains("OFXHEADER", StringComparison.OrdinalIgnoreCase) || start.Contains("<OFX>", StringComparison.OrdinalIgnoreCase);
    }

    public static TransactionStatement Read(string text, FormatSpec spec)
    {
        var lines = new LineIndex(text);
        var records = new List<TransactionRecord>();
        foreach (Match transaction in TransactionBlock().Matches(text))
        {
            if (records.Count == StatementTable.MaxRows)
            {
                throw new UnreadableStatementException($"The file has more than {StatementTable.MaxRows:N0} transactions. Split it into smaller files.");
            }

            records.Add(ReadTransaction(Elements(transaction.Groups["body"].Value), lines.LineOf(transaction.Index)));
        }

        if (records.Count == 0)
        {
            throw new UnreadableStatementException("This OFX file has no transactions in it.");
        }

        var summary = Elements(text);
        var currency = summary.GetValueOrDefault("CURDEF");
        return new TransactionStatement(FileFormat.Ofx, spec, currency?.ToUpperInvariant(), Header, records, Balances(summary));
    }

    private static TransactionRecord ReadTransaction(Dictionary<string, string> fields, int lineNumber)
    {
        var posted = fields.GetValueOrDefault("DTPOSTED", "");
        var amountText = fields.GetValueOrDefault("TRNAMT", "");
        var reference = fields.GetValueOrDefault("FITID") ?? fields.GetValueOrDefault("CHECKNUM") ?? fields.GetValueOrDefault("REFNUM");
        string[] cells = [fields.GetValueOrDefault("TRNTYPE", ""), posted, amountText, reference ?? "", fields.GetValueOrDefault("NAME", ""), fields.GetValueOrDefault("MEMO", "")];
        var payee = fields.GetValueOrDefault("NAME") ?? fields.GetValueOrDefault("MEMO");
        var memo = fields.ContainsKey("NAME") ? fields.GetValueOrDefault("MEMO") : null;

        if (!TryDate(posted, out var bookedOn))
        {
            return new TransactionRecord(lineNumber, cells, null, null, payee, memo, reference, posted.Length == 0 ? "The date is missing." : $"\"{posted}\" is not an OFX date.");
        }

        var decimalSeparator = amountText.Contains('.') ? '.' : ',';
        if (!LocaleNumber.TryParse(amountText, decimalSeparator, out var amount))
        {
            return new TransactionRecord(lineNumber, cells, bookedOn, null, payee, memo, reference, amountText.Length == 0 ? "The amount is missing." : $"\"{amountText}\" is not an amount.");
        }

        return new TransactionRecord(lineNumber, cells, bookedOn, amount, payee, memo, reference, null);
    }

    private static ReportedBalances Balances(Dictionary<string, string> summary)
    {
        DateOnly? from = TryDate(summary.GetValueOrDefault("DTSTART", ""), out var start) ? start : null;
        DateOnly? to = TryDate(summary.GetValueOrDefault("DTASOF", ""), out var asOf) ? asOf : null;
        var amountText = summary.GetValueOrDefault("BALAMT", "");
        decimal? closing = LocaleNumber.TryParse(amountText, amountText.Contains('.') ? '.' : ',', out var balance) ? balance : null;
        return new ReportedBalances(from, null, to, closing);
    }

    private static Dictionary<string, string> Elements(string text)
    {
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match element in Element().Matches(text))
        {
            var value = WebUtility.HtmlDecode(element.Groups["value"].Value).Trim();
            if (value.Length > 0)
            {
                fields.TryAdd(element.Groups["name"].Value, value);
            }
        }

        return fields;
    }

    private static bool TryDate(string text, out DateOnly date) =>
        DateOnly.TryParseExact(text.Length >= 8 ? text[..8] : text, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    [GeneratedRegex(@"<STMTTRN>(?<body>.*?)</STMTTRN>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex TransactionBlock();

    [GeneratedRegex(@"<(?<name>[A-Z0-9.]+)>(?<value>[^<\r\n]*)", RegexOptions.IgnoreCase)]
    private static partial Regex Element();
}
