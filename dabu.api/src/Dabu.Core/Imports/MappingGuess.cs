using System.Globalization;

namespace Dabu.Core.Imports;

public static class MappingGuess
{
    private const int RowsToSearch = 30;

    private static readonly string[] DateWords = ["transaction date", "txn date", "tran date", "posting date", "booking date", "date"];
    private static readonly string[] AmountWords = ["amount"];
    private static readonly string[] DebitWords = ["withdrawal", "debit", "paid out", "money out", "dr"];
    private static readonly string[] CreditWords = ["deposit", "credit", "paid in", "money in", "cr"];
    private static readonly string[] PayeeWords = ["narration", "description", "particulars", "transaction details", "details", "payee", "remarks", "name"];
    private static readonly string[] ReferenceWords = ["reference", "ref no", "ref.", "chq", "cheque", "transaction id", "utr"];
    private static readonly string[] IgnoredWords = ["balance", "value date"];

    public static ColumnMapping? From(IReadOnlyList<string[]> rows)
    {
        var headerIndex = HeaderIndex(rows);
        if (headerIndex is null)
        {
            return null;
        }

        var header = rows[headerIndex.Value].Select(cell => cell.Trim().ToLowerInvariant()).ToArray();
        var taken = new HashSet<int>(Enumerable.Range(0, header.Length).Where(column => IgnoredWords.Any(word => header[column].StartsWith(word, StringComparison.Ordinal))));
        var date = Find(header, DateWords, taken);
        var amount = Find(header, AmountWords, taken);
        var debit = amount is null ? Find(header, DebitWords, taken) : null;
        var credit = amount is null ? Find(header, CreditWords, taken) : null;
        var payee = Find(header, PayeeWords, taken);
        var reference = Find(header, ReferenceWords, taken);
        if (date is null || payee is null || (amount is null && debit is null && credit is null))
        {
            return null;
        }

        var data = rows.Skip(headerIndex.Value + 1).Take(200).ToList();
        int?[] amountColumns = [amount, debit, credit];
        return new ColumnMapping(
            headerIndex.Value + 1,
            date.Value,
            GuessDateOrder(data.Select(row => Cell(row, date.Value))),
            amount,
            debit,
            credit,
            false,
            UsesDecimalComma(data.SelectMany(row => amountColumns.OfType<int>().Select(column => Cell(row, column)))),
            payee.Value,
            null,
            reference);
    }

    private static int? HeaderIndex(IReadOnlyList<string[]> rows)
    {
        for (var index = 0; index < Math.Min(rows.Count, RowsToSearch); index++)
        {
            var cells = rows[index].Select(cell => cell.Trim().ToLowerInvariant()).ToArray();
            var hasDate = cells.Any(cell => DateWords.Any(word => cell.Contains(word, StringComparison.Ordinal)));
            var hasMoney = cells.Any(cell => AmountWords.Concat(DebitWords).Concat(CreditWords).Any(word => Matches(cell, word)));
            if (hasDate && hasMoney)
            {
                return index;
            }
        }

        return null;
    }

    private static int? Find(string[] header, string[] words, HashSet<int> taken)
    {
        foreach (var word in words)
        {
            for (var column = 0; column < header.Length; column++)
            {
                if (!taken.Contains(column) && Matches(header[column], word))
                {
                    taken.Add(column);
                    return column;
                }
            }
        }

        return null;
    }

    private static bool Matches(string cell, string word) =>
        word.Length <= 2
            ? cell == word || cell.StartsWith(word + " ", StringComparison.Ordinal) || cell.StartsWith(word + ".", StringComparison.Ordinal)
            : cell.Contains(word, StringComparison.Ordinal);

    private static DateOrder GuessDateOrder(IEnumerable<string> dates)
    {
        foreach (var text in dates)
        {
            var parts = text.Trim().Split(['/', '-', '.', ' '], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3 || !parts[0].All(char.IsAsciiDigit) || !parts[1].All(char.IsAsciiDigit))
            {
                continue;
            }

            if (parts[0].Length == 4)
            {
                return DateOrder.YearMonthDay;
            }

            if (int.Parse(parts[0], CultureInfo.InvariantCulture) > 12)
            {
                return DateOrder.DayMonthYear;
            }

            if (int.Parse(parts[1], CultureInfo.InvariantCulture) > 12)
            {
                return DateOrder.MonthDayYear;
            }
        }

        return DateOrder.DayMonthYear;
    }

    private static bool UsesDecimalComma(IEnumerable<string> amounts)
    {
        var decimalComma = 0;
        var decimalPoint = 0;
        foreach (var text in amounts.Select(amount => amount.Trim()).Where(amount => amount.Length > 0))
        {
            var lastComma = text.LastIndexOf(',');
            var lastPoint = text.LastIndexOf('.');
            if (lastComma > lastPoint && text.Length - lastComma - 1 is 1 or 2)
            {
                decimalComma++;
            }
            else if (lastPoint > lastComma)
            {
                decimalPoint++;
            }
        }

        return decimalComma > decimalPoint;
    }

    private static string Cell(string[] row, int column) => column < row.Length ? row[column] : "";
}
