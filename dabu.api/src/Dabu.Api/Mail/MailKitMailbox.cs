using System.Net.Sockets;
using Dabu.Core.Mail;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MailKit.Security;

namespace Dabu.Api.Mail;

public sealed class MailKitMailbox(TimeProvider time) : IMailbox
{
    public const int MessagesPerCheck = 200;
    public const int LargestMessage = 1024 * 1024;
    public const int FirstCheckDays = 30;

    public async Task<MailFetch> FetchAsync(MailConnection connection, string password, Func<string, bool> isWanted, CancellationToken cancellationToken)
    {
        using var client = new ImapClient { Timeout = 30_000 };
        try
        {
            await client.ConnectAsync(connection.Host, connection.Port, Options(connection.Security), cancellationToken);
            await client.AuthenticateAsync(connection.UserName, password, cancellationToken);
            var folder = await client.GetFolderAsync(connection.Folder, cancellationToken);
            await folder.OpenAsync(FolderAccess.ReadOnly, cancellationToken);
            var lastUid = connection.UidValidity == folder.UidValidity ? connection.LastUid : 0;
            var uids = lastUid == 0
                ? await folder.SearchAsync(SearchQuery.DeliveredAfter(time.GetUtcNow().UtcDateTime.AddDays(-FirstCheckDays)), cancellationToken)
                : await folder.SearchAsync(new UniqueIdRange(new UniqueId((uint)lastUid + 1), UniqueId.MaxValue), SearchQuery.All, cancellationToken);
            var fresh = uids.Where(uid => uid.Id > lastUid).OrderBy(uid => uid.Id).Take(MessagesPerCheck).ToList();
            var messages = new List<byte[]>();
            if (fresh.Count > 0)
            {
                var summaries = await folder.FetchAsync(fresh, MessageSummaryItems.Envelope | MessageSummaryItems.Size | MessageSummaryItems.UniqueId, cancellationToken);
                foreach (var summary in summaries.Where(summary => summary.Size <= LargestMessage && IsWanted(summary, isWanted)))
                {
                    using var buffer = new MemoryStream();
                    var message = await folder.GetMessageAsync(summary.UniqueId, cancellationToken);
                    await message.WriteToAsync(buffer, cancellationToken);
                    messages.Add(buffer.ToArray());
                }
            }

            await client.DisconnectAsync(true, cancellationToken);
            return new MailFetch(folder.UidValidity, fresh.Count > 0 ? fresh[^1].Id : lastUid, messages);
        }
        catch (AuthenticationException exception)
        {
            throw new MailUnavailableException("The mail server did not accept the user name or password.", exception);
        }
        catch (FolderNotFoundException exception)
        {
            throw new MailUnavailableException($"The mailbox has no folder called {connection.Folder}.", exception);
        }
        catch (Exception exception) when (exception is SocketException or IOException or SslHandshakeException or ImapProtocolException or ImapCommandException or TimeoutException)
        {
            throw new MailUnavailableException($"Dabu could not read mail from {connection.Host}:{connection.Port}. {exception.Message}", exception);
        }
    }

    private static SecureSocketOptions Options(MailSecurity security) => security switch
    {
        MailSecurity.Tls => SecureSocketOptions.SslOnConnect,
        MailSecurity.StartTls => SecureSocketOptions.StartTls,
        _ => SecureSocketOptions.None,
    };

    private static bool IsWanted(IMessageSummary summary, Func<string, bool> isWanted) =>
        summary.Envelope?.From.Mailboxes.Any(mailbox => isWanted(mailbox.Address)) == true;
}
