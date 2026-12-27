namespace Dabu.Core.Mail;

public sealed record MailConnection(
    Guid Id,
    Guid HouseholdId,
    Guid UserId,
    string Host,
    int Port,
    MailSecurity Security,
    string UserName,
    string Folder,
    long? UidValidity,
    long LastUid,
    DateTimeOffset? LastCheckedAt,
    string? LastError,
    int AlertsFound,
    DateTimeOffset CreatedAt);
