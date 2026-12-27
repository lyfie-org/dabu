using Dabu.Core.Imports.Formats;
using Dabu.Core.Mail;

namespace Dabu.Api.Mail;

public sealed record ConnectionView(
    string Host,
    int Port,
    MailSecurity Security,
    string UserName,
    string Folder,
    DateTimeOffset? LastCheckedAt,
    string? LastError,
    int AlertsFound)
{
    public static ConnectionView From(MailConnection connection) =>
        new(
            connection.Host,
            connection.Port,
            connection.Security,
            connection.UserName,
            connection.Folder,
            connection.LastCheckedAt,
            connection.LastError,
            connection.AlertsFound);
}

public sealed record UnplacedView(string FormatId, string FormatName, string? Institution, string Hint, int Count, DateOnly Latest)
{
    public static UnplacedView From(UnplacedAlerts alerts, FormatLibrary formats)
    {
        var spec = formats.Find(alerts.FormatId);
        return new UnplacedView(alerts.FormatId, spec?.Name ?? alerts.FormatId, spec?.Institution, alerts.Hint, alerts.Count, alerts.Latest);
    }
}

public sealed record MailView(ConnectionView? Connection, IReadOnlyList<UnplacedView> Unplaced, IReadOnlyList<string> Banks);
