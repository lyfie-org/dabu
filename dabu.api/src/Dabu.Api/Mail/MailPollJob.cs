using Dabu.Core.Jobs;
using Dabu.Core.Mail;

namespace Dabu.Api.Mail;

public sealed class MailPollJob(IMailConnectionStore connections, MailChecker checker) : IJobHandler
{
    public const string JobKind = "mail-poll";

    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

    public string Kind => JobKind;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        foreach (var connection in await connections.ListAsync(cancellationToken))
        {
            await checker.CheckAsync(connection, cancellationToken);
        }
    }
}
