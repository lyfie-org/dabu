using System.Text.RegularExpressions;

namespace Dabu.Core.Imports.Formats;

public sealed partial record FormatSpec(
    int Schema,
    string Id,
    int Version,
    string Name,
    FormatKind File,
    string? Institution = null,
    string? Country = null,
    FormatLocale? Locale = null,
    TableLayout? Table = null,
    AlertLayout? Alert = null)
{
    public const int CurrentSchema = 1;

    public string Parser => $"{Id}/{Version}";

    public IEnumerable<string> Problems()
    {
        if (Schema != CurrentSchema)
        {
            yield return $"schema {Schema} is not supported; this version of Dabu reads schema {CurrentSchema}";
        }

        if (!IdPattern().IsMatch(Id))
        {
            yield return "id must be lowercase letters, digits and single hyphens";
        }

        if (Version < 1)
        {
            yield return "version must be 1 or more";
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            yield return "name is required";
        }

        if (Country is not null && !CountryPattern().IsMatch(Country))
        {
            yield return "country must be a two-letter ISO code in capitals";
        }

        if (Locale is not null && Locale.DecimalSeparator is not ("." or ","))
        {
            yield return "locale.decimalSeparator must be \".\" or \",\"";
        }

        if (File is FormatKind.Table or FormatKind.Pdf or FormatKind.Qif or FormatKind.Alert && Locale is null)
        {
            yield return $"{File.ToString().ToLowerInvariant()} formats need a locale";
        }

        if (File == FormatKind.Alert)
        {
            foreach (var problem in AlertProblems())
            {
                yield return problem;
            }

            yield break;
        }

        if (Alert is not null)
        {
            yield return "only alert formats have an alert section";
        }

        if (File is not (FormatKind.Table or FormatKind.Pdf))
        {
            if (Table is not null)
            {
                yield return "only table and pdf formats have a table section";
            }

            yield break;
        }

        if (Table is null)
        {
            yield return $"{File.ToString().ToLowerInvariant()} formats need a table section";
            yield break;
        }

        foreach (var problem in TableProblems(Table))
        {
            yield return problem;
        }
    }

    private IEnumerable<string> AlertProblems()
    {
        if (Table is not null)
        {
            yield return "only table and pdf formats have a table section";
        }

        if (Alert is null)
        {
            yield return "alert formats need an alert section";
            yield break;
        }

        foreach (var problem in Alert.Problems())
        {
            yield return problem;
        }
    }

    private IEnumerable<string> TableProblems(TableLayout table)
    {
        if (table.Header.Count == 0 || table.Header.Any(string.IsNullOrWhiteSpace))
        {
            yield return "table.header must list every column name";
            yield break;
        }

        var missing = table.Columns.Named().Where(name => table.IndexOf(name) is null).ToList();
        foreach (var name in missing)
        {
            yield return $"table.columns names \"{name}\", which is not in table.header";
        }

        if (missing.Count > 0)
        {
            yield break;
        }

        if (table.MappingAt(0, 0, Locale!).Problem(table.Header.Count) is { } problem)
        {
            yield return $"table.columns: {problem}";
        }
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex IdPattern();

    [GeneratedRegex("^[A-Z]{2}$")]
    private static partial Regex CountryPattern();
}
