namespace Dabu.Core.Imports;

public sealed class LineIndex
{
    private readonly List<int> starts = [0];

    public LineIndex(string text)
    {
        for (var position = 0; position < text.Length; position++)
        {
            if (text[position] == '\n')
            {
                starts.Add(position + 1);
            }
        }
    }

    public int LineOf(int position)
    {
        var found = starts.BinarySearch(position);
        return found >= 0 ? found + 1 : ~found;
    }
}
