namespace Dabu.Core.Security;

public sealed record Passkey(
    byte[] Id,
    Guid UserId,
    byte[] PublicKey,
    long SignCount,
    string Name,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastUsedAt);
