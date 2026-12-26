using Dabu.Core.Imports.Formats;

namespace Dabu.Core.Imports;

public static class QifReader
{
    private static readonly string[] Header = ["Date", "Amount", "Payee", "Memo", "Number", "Category"];
    private static readonly string[] TransactionTypes = ["bank", "cash", "ccard", "oth a", "oth l"];

    public static bool Recognises(string text)
    {
        var start = text.TrimStart();
        return start.StartsWith("!Type:", StringComparison.OrdinalIgnoreCase) || start.StartsWith("!Account", StringComparison.OrdinalIgnoreCase)
            || start.StartsWith("!Option", StringComparison.OrdinalIgnoreCase);
    }

    public static TransactionStatement Read(string text, FormatSpec spec)
    {
        var locale = spec.Locale!;
        var records = new List<TransactionRecord>();
        var fields = new Dictionary<char, string>();
        var inTransactions = false;
        var recordStart = 0;
        var lineNumber = 0;
        foreach (var rawLine in text.Split('\n'))
        {
            lineNumber++;
            var line = rawLine.TrimEnd('\r');
            if (line.StartsWith('!'))
            {
                inTransactions = line.StartsWith("!Type:", StringComparison.OrdinalIgnoreCase)
                    && TransactionTypes.Contains(line[6..].Trim().ToLowerInvariant());
                fields.Clear();
                continue;
            }

            if (!inTransactions || line.Length == 0)
            {
                continue;
            }

            if (line[0] == '^')
            {
                if (fields.Count > 0)
                {
                    AddRecord(records, fields, recordStart, locale);
                }

                fields.Clear();
                continue;
            }

            if (fields.Count == 0)
            {
                recordStart = lineNumber;
            }

            fields.TryAdd(char.ToUpperInvariant(line[0]), line[1..].Trim());
        }

        if (records.Count == 0)
        {
            throw new UnreadableStatementException("This QIF file has no bank, cash or card transactions in it.");
        }

        return new TransactionStatement(FileFormat.Qif, spec, null, Header, records, ReportedBalances.None);
    }

    private static void AddRecord(List<TransactionRecord> records, Dictionary<char, string> fields, int lineNumber, FormatLocale locale)
    {
        if (records.Count == StatementTable.MaxRows)
        {
            throw new UnreadableStatementException($"The file has more than {StatementTable.MaxRows:N0} transactions. Split it into smaller files.");
        }

        var dateText = fields.GetValueOrDefault('D', "");
        var amountText = fields.GetValueOrDefault('T') ?? fields.GetValueOrDefault('U', "");
        var payee = fields.GetValueOrDefault('P');
        var memo = fields.GetValueOrDefault('M');
        var number = fields.GetValueOrDefault('N');
        string[] cells = [dateText, amountText, payee ?? "", memo ?? "", number ?? "", fields.GetValueOrDefault('L', "")];

        if (!DateText.TryParse(dateText.Replace('\'', '/').Replace(" ", "", StringComparison.Ordinal), locale.DateOrder, out var bookedOn))
        {
            records.Add(new TransactionRecord(lineNumber, cells, null, null, payee, memo, number, dateText.Length == 0 ? "The date is missing." : $"\"{dateText}\" is not a date in this format."));
            return;
        }

        if (!LocaleNumber.TryParse(amountText, locale.DecimalSeparator[0], out var amount))
        {
            records.Add(new TransactionRecord(lineNumber, cells, bookedOn, null, payee, memo, number, amountText.Length == 0 ? "The amount is missing." : $"\"{amountText}\" is not an amount."));
            return;
        }

        records.Add(new TransactionRecord(lineNumber, cells, bookedOn, amount, payee ?? memo, payee is null ? null : memo, number, null));
    }
}
