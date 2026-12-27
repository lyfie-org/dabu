using System.Text.RegularExpressions;

namespace Dabu.Core.Imports.Formats;

public sealed record AlertMessage(string Direction, string Pattern)
{
    public static readonly string[] RequiredGroups = ["amount", "account"];

    public bool IsDebit => Direction == "debit";

    public Regex Compile() => new(Pattern, RegexOptions.NonBacktracking | RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(250));
}
