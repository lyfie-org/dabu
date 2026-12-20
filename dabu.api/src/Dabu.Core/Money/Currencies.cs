using System.Diagnostics.CodeAnalysis;

namespace Dabu.Core.Money;

public static class Currencies
{
    private static readonly Dictionary<string, Currency> ByCode = Load();

    public static IEnumerable<Currency> All => ByCode.Values.OrderBy(currency => currency.Code, StringComparer.Ordinal);

    public static bool TryFind(string code, [NotNullWhen(true)] out Currency? currency) =>
        ByCode.TryGetValue(code, out currency);

    public static Currency Find(string code) =>
        TryFind(code, out var currency) ? currency : throw new KeyNotFoundException($"{code} is not an ISO 4217 currency with minor units.");

    private static Dictionary<string, Currency> Load()
    {
        using var stream = typeof(Currencies).Assembly.GetManifestResourceStream("Dabu.Currencies.csv")!;
        using var reader = new StreamReader(stream);
        reader.ReadLine();
        var currencies = new Dictionary<string, Currency>(StringComparer.Ordinal);
        while (reader.ReadLine() is { Length: > 0 } line)
        {
            var fields = line.Split(',', 3);
            currencies[fields[0]] = new Currency(fields[0], int.Parse(fields[1]), fields[2]);
        }

        return currencies;
    }
}
