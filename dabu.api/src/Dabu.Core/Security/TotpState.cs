namespace Dabu.Core.Security;

public sealed record TotpState(byte[] Secret, DateTimeOffset? ConfirmedAt, long LastUsedStep);
