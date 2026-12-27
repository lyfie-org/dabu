using Dabu.Core.Imports.Formats;
using Dabu.Core.Mail;

namespace Dabu.Api.Mail;

public sealed class MailChecker(IMailConnectionStore connections, IMailbox mailbox, AlertIntake intake, FormatLibrary formats, TimeProvider time)
{
    public async Task<MailCheck> CheckAsync(MailConnection connection, CancellationToken cancellationToken)
    {
        MailCheck check;
        try
        {
            var password = await connections.PasswordAsync(connection.Id, cancellationToken);
            var fetch = await mailbox.FetchAsync(connection, password, formats.KnowsSender, cancellationToken);
            var found = 0;
            foreach (var message in fetch.Messages)
            {
                if (await intake.TakeAsync(connection, message, cancellationToken))
                {
                    found++;
                }
            }

            check = new MailCheck(fetch.UidValidity, fetch.LastUid, time.GetUtcNow(), null, found);
        }
        catch (MailUnavailableException exception)
        {
            check = new MailCheck(connection.UidValidity ?? 0, connection.LastUid, time.GetUtcNow(), exception.Message, 0);
        }

        await connections.RecordCheckAsync(connection.Id, check, cancellationToken);
        return check;
    }
}
