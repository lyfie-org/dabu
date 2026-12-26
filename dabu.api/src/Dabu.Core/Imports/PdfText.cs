using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Exceptions;

namespace Dabu.Core.Imports;

public static class PdfText
{
    public const int MaxPages = 300;
    public const int MaxWords = 400_000;

    public static IReadOnlyList<PdfLine> Lines(byte[] content, string? password)
    {
        try
        {
            using var document = PdfDocument.Open(content, new ParsingOptions { Password = password ?? "" });
            if (document.NumberOfPages > MaxPages)
            {
                throw new UnreadableStatementException($"The PDF has more than {MaxPages} pages. Download a shorter statement.");
            }

            var lines = new List<PdfLine>();
            var words = 0;
            foreach (var page in document.GetPages())
            {
                var pageWords = page.GetWords().Where(word => !string.IsNullOrWhiteSpace(word.Text)).ToList();
                words += pageWords.Count;
                if (words > MaxWords)
                {
                    throw new UnreadableStatementException("The PDF has too much text to be a statement.");
                }

                lines.AddRange(LinesOf(page.Number, pageWords));
            }

            if (lines.Count == 0)
            {
                throw new UnreadableStatementException("This PDF has no text in it, so it is probably a scan. Dabu cannot read scanned statements.");
            }

            return lines;
        }
        catch (PdfDocumentEncryptedException)
        {
            throw new PasswordRequiredException(string.IsNullOrEmpty(password)
                ? "This PDF is protected by a password. Enter it to read the statement; Dabu does not keep it."
                : "That password does not open this PDF.");
        }
        catch (Exception exception) when (exception is not UnreadableStatementException)
        {
            throw new UnreadableStatementException("This PDF could not be read. It may be damaged; try downloading it again.");
        }
    }

    private static IEnumerable<PdfLine> LinesOf(int pageNumber, List<Word> words)
    {
        var ordered = words
            .Select(word => (Word: word, Baseline: word.Letters[0].StartBaseLine.Y, Height: Math.Max(word.Letters[0].PointSize, 1)))
            .OrderByDescending(word => word.Baseline)
            .ThenBy(word => word.Word.BoundingBox.Left)
            .ToList();
        var current = new List<(Word Word, double Baseline, double Height)>();
        foreach (var word in ordered)
        {
            if (current.Count > 0 && current[0].Baseline - word.Baseline > current[0].Height * 0.4)
            {
                yield return ToLine(pageNumber, current);
                current = [];
            }

            current.Add(word);
        }

        if (current.Count > 0)
        {
            yield return ToLine(pageNumber, current);
        }
    }

    private static PdfLine ToLine(int pageNumber, List<(Word Word, double Baseline, double Height)> words) =>
        new(
            pageNumber,
            words[0].Baseline,
            words.Max(word => word.Height),
            words.OrderBy(word => word.Word.BoundingBox.Left)
                .Select(word => new PdfWord(word.Word.Text, word.Word.BoundingBox.Left, word.Word.BoundingBox.Right))
                .ToList());
}
