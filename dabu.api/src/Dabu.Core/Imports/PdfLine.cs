namespace Dabu.Core.Imports;

public sealed record PdfLine(int Page, double Baseline, double Height, IReadOnlyList<PdfWord> Words)
{
    public IReadOnlyList<PdfWord> Cells()
    {
        var cells = new List<PdfWord>();
        foreach (var word in Words)
        {
            if (cells.Count > 0 && word.Left - cells[^1].Right < Height * 0.6)
            {
                cells[^1] = new PdfWord($"{cells[^1].Text} {word.Text}", cells[^1].Left, word.Right);
            }
            else
            {
                cells.Add(word);
            }
        }

        return cells;
    }

    public string[] CellTexts() => Cells().Select(cell => cell.Text).ToArray();
}
