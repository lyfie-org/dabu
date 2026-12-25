using System.Security.Cryptography;
using System.Text;
using Dabu.Core.Money;

namespace Dabu.Core.Imports;

public static class Redaction
{
    private static readonly HashSet<string> KeptWords = new(
        [
            "upi", "neft", "imps", "rtgs", "atm", "pos", "ach", "nach", "ecs", "emi", "chq", "cheque", "cash", "dr", "cr", "to", "by", "from",
            "transfer", "trf", "int", "interest", "salary", "sal", "refund", "rev", "reversal", "card", "debit", "credit", "payment", "pmt",
            "wdl", "dep", "deposit", "withdrawal", "online", "bank", "chg", "charges", "fee", "gst", "tax", "tds", "opening", "closing",
            "balance", "total", "bil", "inb", "mb", "ib", "nfs", "ecom", "sepa", "iban", "bic", "ref", "fx", "markup", "autopay", "si",
            "mandate", "cashback", "reward", "points", "jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "sept", "oct", "nov",
            "dec", "january", "february", "march", "april", "june", "july", "august", "september", "october", "november", "december",
        ],
        StringComparer.OrdinalIgnoreCase);

    public static string ToCsv(IReadOnlyList<string[]> rows, int? headerIndex)
    {
        var csv = new StringBuilder();
        for (var index = 0; index < rows.Count; index++)
        {
            var cells = index == headerIndex ? rows[index] : rows[index].Select(Scramble);
            csv.AppendJoin(',', cells.Select(Quote)).Append("\r\n");
        }

        return csv.ToString();
    }

    public static string Scramble(string cell)
    {
        if (cell.Trim().Length == 0 || IsDate(cell))
        {
            return cell;
        }

        var scrambled = new StringBuilder(cell.Length);
        var position = 0;
        while (position < cell.Length)
        {
            var character = cell[position];
            if (char.IsLetter(character))
            {
                var end = position;
                while (end < cell.Length && char.IsLetter(cell[end]))
                {
                    end++;
                }

                var word = cell[position..end];
                scrambled.Append(Kept(word) ? word : Letters(word));
                position = end;
            }
            else if (char.IsAsciiDigit(character))
            {
                var startsNumber = position == 0 || !char.IsAsciiDigit(cell[position - 1]);
                scrambled.Append(startsNumber && character != '0' ? (char)('1' + RandomNumberGenerator.GetInt32(9)) : (char)('0' + RandomNumberGenerator.GetInt32(10)));
                position++;
            }
            else
            {
                scrambled.Append(character);
                position++;
            }
        }

        return scrambled.ToString();
    }

    private static bool Kept(string word) => KeptWords.Contains(word) || (word.Length == 3 && word.All(char.IsUpper) && Currencies.TryFind(word, out _));

    private static string Letters(string word)
    {
        var letters = new char[word.Length];
        for (var index = 0; index < word.Length; index++)
        {
            var letter = (char)('a' + RandomNumberGenerator.GetInt32(26));
            letters[index] = char.IsUpper(word[index]) ? char.ToUpperInvariant(letter) : letter;
        }

        return new string(letters);
    }

    private static bool IsDate(string cell) =>
        DateText.TryParse(cell, DateOrder.DayMonthYear, out _) || DateText.TryParse(cell, DateOrder.MonthDayYear, out _);

    private static string Quote(string cell) =>
        cell.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? $"\"{cell.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : cell;
}
