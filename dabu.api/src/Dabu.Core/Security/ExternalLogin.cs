namespace Dabu.Core.Security;

public sealed record ExternalLogin(string Issuer, string Subject, Guid UserId, DateTimeOffset CreatedAt);
