using System.Security.Cryptography;
using System.Text;

namespace Dabu.Core.Security;

public static class RecoveryCodes
{
    public const int Count = 10;

    private const string Alphabet = "abcdefghjkmnpqrstuvwxyz23456789";
    private const int GroupLength = 5;

    public static IReadOnlyList<string> Generate() =>
        Enumerable.Range(0, Count).Select(_ => $"{RandomGroup()}-{RandomGroup()}").ToList();

    public static byte[] Hash(string code) => SHA256.HashData(Encoding.ASCII.GetBytes(Normalize(code)));

    private static string Normalize(string code) =>
        new string(code.Where(char.IsAsciiLetterOrDigit).ToArray()).ToLowerInvariant();

    private static string RandomGroup() => RandomNumberGenerator.GetString(Alphabet, GroupLength);
}
