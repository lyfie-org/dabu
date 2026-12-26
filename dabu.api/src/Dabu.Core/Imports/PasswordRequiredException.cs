namespace Dabu.Core.Imports;

public sealed class PasswordRequiredException(string message) : UnreadableStatementException(message);
