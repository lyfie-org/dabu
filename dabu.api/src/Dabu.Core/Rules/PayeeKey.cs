using System.Text.RegularExpressions;

namespace Dabu.Core.Rules;

public static partial class PayeeKey
{
    private const int Words = 4;

    private static readonly HashSet<string> ChannelWords = new(
        ["upi", "neft", "imps", "rtgs", "pos", "ach", "nach", "ecs", "mb", "ib", "inb", "to", "by", "from", "transfer", "trf", "dr", "cr",
            "p2m", "p2a", "ref", "txn", "vpa", "mmt", "bil", "onl", "ecom", "pur", "pcd", "atw", "card", "debit", "credit"],
        StringComparer.Ordinal);

    public static string? Of(string? payee)
    {
        if (string.IsNullOrWhiteSpace(payee))
        {
            return null;
        }

        var words = Letters().Matches(payee.ToLowerInvariant())
            .Select(match => match.Value)
            .Where(word => word.Length > 1 && !ChannelWords.Contains(word))
            .Take(Words)
            .ToList();
        return words.Count == 0 ? null : string.Join(' ', words);
    }

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Letters();
}
