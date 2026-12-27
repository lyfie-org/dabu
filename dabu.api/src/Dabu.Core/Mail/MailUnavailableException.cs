namespace Dabu.Core.Mail;

public sealed class MailUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
