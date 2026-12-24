using System.Text;

namespace Dabu.Core.Imports;

public static class CsvReader
{
    private const int MaxSampleRows = 40;
    private static readonly char[] Delimiters = [',', ';', '\t', '|'];
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static IReadOnlyList<string[]> Read(ReadOnlySpan<byte> content)
    {
        if (content.Contains((byte)0))
        {
            throw new UnreadableStatementException("This is not a CSV or Excel file.");
        }

        var text = Decode(content);
        var rows = Parse(text, DetectDelimiter(text), StatementTable.MaxRows + 1);
        if (rows.Count > StatementTable.MaxRows)
        {
            throw new UnreadableStatementException($"The file has more than {StatementTable.MaxRows:N0} rows. Split it into smaller files.");
        }

        if (rows.Any(row => row.Length > StatementTable.MaxColumns))
        {
            throw new UnreadableStatementException($"A row has more than {StatementTable.MaxColumns} columns.");
        }

        return rows;
    }

    private static string Decode(ReadOnlySpan<byte> content)
    {
        if (content.StartsWith(Encoding.UTF8.Preamble))
        {
            content = content[Encoding.UTF8.Preamble.Length..];
        }

        try
        {
            return StrictUtf8.GetString(content);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(content);
        }
    }

    private static char DetectDelimiter(string text)
    {
        var sample = text[..Math.Min(text.Length, 64 * 1024)];
        var best = Delimiters[0];
        var bestScore = 0;
        foreach (var delimiter in Delimiters)
        {
            var counts = Parse(sample, delimiter, MaxSampleRows).Select(row => row.Length).Where(count => count > 1).ToList();
            if (counts.Count == 0)
            {
                continue;
            }

            var usual = counts.GroupBy(count => count).OrderByDescending(group => group.Count()).ThenByDescending(group => group.Key).First();
            var score = usual.Count() * 1000 + usual.Key;
            if (score > bestScore)
            {
                best = delimiter;
                bestScore = score;
            }
        }

        return best;
    }

    private static List<string[]> Parse(string text, char delimiter, int maxRows)
    {
        var rows = new List<string[]>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        var position = 0;
        while (position < text.Length)
        {
            var character = text[position];
            if (quoted)
            {
                if (character == '"' && position + 1 < text.Length && text[position + 1] == '"')
                {
                    field.Append('"');
                    position += 2;
                    continue;
                }

                if (character == '"')
                {
                    quoted = false;
                }
                else
                {
                    field.Append(character);
                }

                position++;
                continue;
            }

            if (character == '"' && field.Length == 0)
            {
                quoted = true;
            }
            else if (character == delimiter)
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else if (character is '\r' or '\n')
            {
                if (character == '\r' && position + 1 < text.Length && text[position + 1] == '\n')
                {
                    position++;
                }

                if (!EndRow(rows, fields, field, maxRows))
                {
                    return rows;
                }
            }
            else
            {
                field.Append(character);
            }

            position++;
        }

        if (field.Length > 0 || fields.Count > 0)
        {
            EndRow(rows, fields, field, maxRows);
        }

        return rows;
    }

    private static bool EndRow(List<string[]> rows, List<string> fields, StringBuilder field, int maxRows)
    {
        fields.Add(field.ToString());
        field.Clear();
        rows.Add([.. fields]);
        fields.Clear();
        return rows.Count < maxRows;
    }
}
