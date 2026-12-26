using System.Text.RegularExpressions;

namespace Dabu.Core.Imports;

public static partial class PdfTable
{
    public static IReadOnlyList<string[]> Rows(IReadOnlyList<PdfLine> lines, int? headerLine)
    {
        if (headerLine is not { } headerIndex)
        {
            return lines.Select(line => line.CellTexts()).ToList();
        }

        var header = lines[headerIndex].Cells();
        var headerTexts = header.Select(cell => cell.Text).ToArray();
        var columnStarts = header.Skip(1).Select(cell => cell.Left).ToArray();
        var repeatedHeaders = RepeatedHeaders(lines, headerIndex, headerTexts);
        var rows = lines.Take(headerIndex).Select(line => line.CellTexts()).ToList();
        rows.Add(headerTexts);
        PdfLine? previous = null;
        var endedPage = 0;
        for (var index = headerIndex + 1; index < lines.Count; index++)
        {
            var line = lines[index];
            if (line.Page == endedPage || (repeatedHeaders.TryGetValue(line.Page, out var repeatedAt) && index <= repeatedAt))
            {
                previous = null;
                continue;
            }

            var cells = Assign(line, columnStarts);
            if (previous is not null && line.Page == previous.Page && previous.Baseline - line.Baseline > line.Height * 3 && !cells.Any(IsDate))
            {
                endedPage = line.Page;
                previous = null;
                continue;
            }

            if (previous is not null && line.Page == previous.Page && previous.Baseline - line.Baseline <= line.Height * 2.2 && IsContinuation(cells))
            {
                Append(rows[^1], cells);
            }
            else
            {
                rows.Add(cells);
            }

            previous = line;
        }

        return rows;
    }

    private static Dictionary<int, int> RepeatedHeaders(IReadOnlyList<PdfLine> lines, int headerIndex, string[] headerTexts)
    {
        var repeated = new Dictionary<int, int>();
        for (var index = headerIndex + 1; index < lines.Count; index++)
        {
            if (lines[index].Page != lines[headerIndex].Page && !repeated.ContainsKey(lines[index].Page)
                && lines[index].CellTexts().SequenceEqual(headerTexts, StringComparer.OrdinalIgnoreCase))
            {
                repeated[lines[index].Page] = index;
            }
        }

        return repeated;
    }

    private static string[] Assign(PdfLine line, double[] columnStarts)
    {
        var cells = Enumerable.Repeat("", columnStarts.Length + 1).ToArray();
        foreach (var word in line.Words)
        {
            var column = columnStarts.Count(start => start <= word.Right - 0.5);
            cells[column] = cells[column].Length == 0 ? word.Text : $"{cells[column]} {word.Text}";
        }

        return cells;
    }

    private static bool IsContinuation(string[] cells) =>
        cells.Any(cell => cell.Length > 0)
        && !cells.Any(cell => Money().IsMatch(cell) || IsDate(cell));

    private static bool IsDate(string cell) =>
        DateText.TryParse(cell, DateOrder.DayMonthYear, out _) || DateText.TryParse(cell, DateOrder.MonthDayYear, out _);

    private static void Append(string[] row, string[] continuation)
    {
        for (var column = 0; column < row.Length && column < continuation.Length; column++)
        {
            if (continuation[column].Length > 0)
            {
                row[column] = row[column].Length == 0 ? continuation[column] : $"{row[column]} {continuation[column]}";
            }
        }
    }

    [GeneratedRegex(@"^[-+(]?\d[\d,.' ]*[.,]\d{1,2}\)?\s*(Cr|Dr|CR|DR)?\.?$")]
    private static partial Regex Money();
}
