using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using MimeKit;

namespace Dabu.Core.Imports;

public sealed partial record AlertMail(string From, string MessageId, DateTimeOffset Sent, string Subject, string Text)
{
    public static AlertMail Read(byte[] raw)
    {
        MimeMessage message;
        try
        {
            using var stream = new MemoryStream(raw);
            message = MimeMessage.Load(stream);
        }
        catch (FormatException)
        {
            throw new UnreadableStatementException("This is not an email Dabu can read.");
        }

        var from = message.From.Mailboxes.FirstOrDefault()?.Address ?? "";
        var body = message.TextBody ?? Html(message.HtmlBody ?? "");
        var messageId = string.IsNullOrWhiteSpace(message.MessageId) ? Convert.ToHexStringLower(SHA256.HashData(raw)) : message.MessageId;
        return new AlertMail(from.ToLowerInvariant(), messageId, message.Date, message.Subject ?? "", Whitespace().Replace(body, " ").Trim());
    }

    private static string Html(string html) => WebUtility.HtmlDecode(Tags().Replace(Hidden().Replace(html, " "), " "));

    [GeneratedRegex(@"<(script|style)\b.*?</\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Hidden();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
