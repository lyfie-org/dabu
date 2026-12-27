namespace Dabu.Core.Mail;

public interface IMailbox
{
    Task<MailFetch> FetchAsync(MailConnection connection, string password, Func<string, bool> isWanted, CancellationToken cancellationToken);
}
