using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Dabu.Core.Imports;

public static class Fingerprints
{
    public static IReadOnlyList<string?> Of(IReadOnlyList<StatementLine> lines)
    {
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        var fingerprints = new List<string?>(lines.Count);
        foreach (var line in lines)
        {
            if (line.Problem is not null)
            {
                fingerprints.Add(null);
                continue;
            }

            var basis = line.Reference is { } reference ? $"ref:{reference}" : $"row:{RowHash(line)}";
            var occurrence = seen[basis] = seen.GetValueOrDefault(basis) + 1;
            fingerprints.Add($"{basis}#{occurrence}");
        }

        return fingerprints;
    }

    private static string RowHash(StatementLine line)
    {
        var text = $"{line.BookedOn:yyyy-MM-dd}|{line.MinorUnits!.Value.ToString(CultureInfo.InvariantCulture)}|{line.Payee}|{line.Memo}";
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToLowerInvariant())));
    }
}
