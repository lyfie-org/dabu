namespace Dabu.Core.Mail;

public sealed record MailFetch(long UidValidity, long LastUid, IReadOnlyList<byte[]> Messages);
