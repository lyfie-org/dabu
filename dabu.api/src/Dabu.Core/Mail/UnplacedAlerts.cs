namespace Dabu.Core.Mail;

public sealed record UnplacedAlerts(string FormatId, string Hint, int Count, DateOnly Latest);
