namespace Dabu.Core.Mail;

public sealed record MailAlert(
    Guid Id,
    Guid HouseholdId,
    Guid UserId,
    string FormatId,
    string Hint,
    string MessageId,
    DateTimeOffset ReceivedAt,
    string FileSha256,
    DateOnly BookedOn,
    decimal Amount,
    string? Payee,
    string? Reference,
    Guid? BatchId);
