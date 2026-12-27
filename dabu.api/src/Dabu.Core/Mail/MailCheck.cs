namespace Dabu.Core.Mail;

public sealed record MailCheck(long UidValidity, long LastUid, DateTimeOffset CheckedAt, string? Error, int AlertsFound);
