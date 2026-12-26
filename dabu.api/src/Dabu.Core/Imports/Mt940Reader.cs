using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Dabu.Core.Imports.Formats;

namespace Dabu.Core.Imports;

public static partial class Mt940Reader
{
    private static readonly string[] Header = ["Date", "Amount", "Customer reference", "Bank reference", "Information"];

    public static bool Recognises(string text)
    {
        var start = text[..Math.Min(text.Length, 8192)];
        return start.Contains(":20:", StringComparison.Ordinal) && (start.Contains(":60F:", StringComparison.Ordinal) || start.Contains(":60M:", StringComparison.Ordinal));
    }

    public static TransactionStatement Read(string text, FormatSpec spec)
    {
        var fields = Fields(text);
        var accounts = fields.Where(field => field.Tag == "25").Select(field => field.Value.Trim()).Distinct().ToList();
        if (accounts.Count > 1)
        {
            throw new UnreadableStatementException("This file has statements for more than one account. Export one account at a time.");
        }

        var records = new List<TransactionRecord>();
        for (var index = 0; index < fields.Count; index++)
        {
            if (fields[index].Tag != "61")
            {
                continue;
            }

            if (records.Count == StatementTable.MaxRows)
            {
                throw new UnreadableStatementException($"The file has more than {StatementTable.MaxRows:N0} transactions. Split it into smaller files.");
            }

            var information = index + 1 < fields.Count && fields[index + 1].Tag == "86" ? fields[index + 1].Value : "";
            records.Add(ReadLine(fields[index], information));
        }

        if (records.Count == 0)
        {
            throw new UnreadableStatementException("This MT940 file has no statement lines in it.");
        }

        var opening = Balance(fields.FirstOrDefault(field => field.Tag is "60F" or "60M"));
        var closing = Balance(fields.LastOrDefault(field => field.Tag is "62F" or "62M"));
        var balances = new ReportedBalances(opening.On?.AddDays(1), opening.Amount, closing.On, closing.Amount);
        return new TransactionStatement(FileFormat.Mt940, spec, opening.Currency ?? closing.Currency, Header, records, balances);
    }

    private static (DateOnly? On, string? Currency, decimal? Amount) Balance(Field? field)
    {
        if (field is null || BalancePattern().Match(field.Value) is not { Success: true } balance)
        {
            return (null, null, null);
        }

        DateOnly? on = DateOnly.TryParseExact(balance.Groups["date"].Value, "yyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
        decimal? amount = LocaleNumber.TryParse(balance.Groups["amount"].Value, ',', out var value) ? (balance.Groups["mark"].Value == "D" ? -value : value) : null;
        return (on, balance.Groups["currency"].Value, amount);
    }

    private static TransactionRecord ReadLine(Field field, string information)
    {
        var (payee, memo, endToEnd) = Describe(information);
        var match = StatementLinePattern().Match(field.Value);
        if (!match.Success)
        {
            return new TransactionRecord(field.LineNumber, [field.Value, "", "", "", information], null, null, payee, memo, null, "This :61: line is not in the MT940 layout.");
        }

        var customerReference = match.Groups["customer"].Value.Trim();
        var bankReference = match.Groups["bank"].Value.Trim();
        var reference = customerReference.Length > 0 && !customerReference.Equals("NONREF", StringComparison.OrdinalIgnoreCase)
            ? customerReference
            : endToEnd ?? bankReference;
        var mark = match.Groups["mark"].Value;
        var amountText = match.Groups["amount"].Value;
        string[] cells = [match.Groups["value"].Value + match.Groups["entry"].Value, (mark is "D" or "RC" ? "-" : "") + amountText, customerReference, bankReference, information];

        if (!TryBookingDate(match.Groups["value"].Value, match.Groups["entry"].Value, out var bookedOn))
        {
            return new TransactionRecord(field.LineNumber, cells, null, null, payee, memo, NullIfEmpty(reference), $"\"{match.Groups["value"].Value}\" is not a date.");
        }

        if (!LocaleNumber.TryParse(amountText, ',', out var amount))
        {
            return new TransactionRecord(field.LineNumber, cells, bookedOn, null, payee, memo, NullIfEmpty(reference), $"\"{amountText}\" is not an amount.");
        }

        var signed = mark is "D" or "RC" ? -amount : amount;
        return new TransactionRecord(field.LineNumber, cells, bookedOn, signed, payee, memo, NullIfEmpty(reference), null);
    }

    private static (string? Payee, string? Memo, string? EndToEnd) Describe(string information)
    {
        var subfields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match subfield in SubfieldPattern().Matches(information))
        {
            subfields.TryAdd(subfield.Groups["code"].Value, subfield.Groups["text"].Value.Replace("\n", "", StringComparison.Ordinal));
        }

        if (subfields.Count == 0)
        {
            return (NullIfEmpty(information), null, null);
        }

        var name = Join(subfields, ["32", "33"]);
        var purpose = Join(subfields, ["20", "21", "22", "23", "24", "25", "26", "27", "28", "29", "60", "61", "62", "63"]);
        var sepa = SepaFields(purpose ?? "");
        var memo = sepa.GetValueOrDefault("SVWZ") ?? (sepa.Count == 0 ? purpose : null);
        var endToEnd = sepa.GetValueOrDefault("EREF") is { } reference && !reference.Equals("NOTPROVIDED", StringComparison.OrdinalIgnoreCase) ? reference : null;
        if (name is not null)
        {
            return (name, memo, endToEnd);
        }

        return subfields.GetValueOrDefault("00") is { Length: > 0 } postingText ? (postingText.Trim(), memo, endToEnd) : (memo, null, endToEnd);
    }

    private static Dictionary<string, string> SepaFields(string purpose)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        var keywords = SepaKeyword().Matches(purpose);
        for (var index = 0; index < keywords.Count; index++)
        {
            var start = keywords[index].Index + keywords[index].Length;
            var end = index + 1 < keywords.Count ? keywords[index + 1].Index : purpose.Length;
            fields.TryAdd(keywords[index].Groups["keyword"].Value, purpose[start..end].Trim());
        }

        return fields;
    }

    private static string? Join(Dictionary<string, string> subfields, string[] codes)
    {
        var text = string.Concat(codes.Select(code => subfields.GetValueOrDefault(code, "")));
        return NullIfEmpty(text);
    }

    private static bool TryBookingDate(string valueDate, string entryDate, out DateOnly date)
    {
        date = default;
        if (!DateOnly.TryParseExact(valueDate, "yyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value))
        {
            return false;
        }

        if (entryDate.Length != 4)
        {
            date = value;
            return true;
        }

        var month = int.Parse(entryDate[..2], CultureInfo.InvariantCulture);
        var day = int.Parse(entryDate[2..], CultureInfo.InvariantCulture);
        var year = value.Year + (month - value.Month) switch
        {
            < -6 => 1,
            > 6 => -1,
            _ => 0,
        };
        if (month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
        {
            return false;
        }

        date = new DateOnly(year, month, day);
        return true;
    }

    private static List<Field> Fields(string text)
    {
        var fields = new List<Field>();
        var lineNumber = 0;
        foreach (var rawLine in text.Split('\n'))
        {
            lineNumber++;
            var line = rawLine.TrimEnd('\r');
            var tag = TagPattern().Match(line);
            if (tag.Success)
            {
                fields.Add(new Field(tag.Groups["tag"].Value, lineNumber, new StringBuilder(line[tag.Length..])));
            }
            else if (fields.Count > 0 && line.Length > 0 && !line.StartsWith('-') && !line.StartsWith('{'))
            {
                fields[^1].Text.Append('\n').Append(line);
            }
        }

        return fields;
    }

    private static string? NullIfEmpty(string text)
    {
        var trimmed = text.Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }

    private sealed record Field(string Tag, int LineNumber, StringBuilder Text)
    {
        public string Value => Text.ToString();
    }

    [GeneratedRegex(@"^(\{4:)?:(?<tag>\d{2}[A-Z]?):")]
    private static partial Regex TagPattern();

    [GeneratedRegex(@"^(?<value>\d{6})(?<entry>\d{4})?(?<mark>RC|RD|C|D)[A-Z]?(?<amount>\d{1,12},\d{0,2})[NSF][A-Z0-9]{3}(?<customer>[^/\n]{0,16}?)(//(?<bank>[^\n]{0,16}))?(\n|$)")]
    private static partial Regex StatementLinePattern();

    [GeneratedRegex(@"^(?<mark>[CD])(?<date>\d{6})(?<currency>[A-Z]{3})(?<amount>\d{1,15},\d{0,2})")]
    private static partial Regex BalancePattern();

    [GeneratedRegex(@"(?<keyword>EREF|KREF|MREF|CRED|DEBT|SVWZ|ABWA|ABWE)\+")]
    private static partial Regex SepaKeyword();

    [GeneratedRegex(@"\?(?<code>\d{2})(?<text>[^?]*)")]
    private static partial Regex SubfieldPattern();
}
