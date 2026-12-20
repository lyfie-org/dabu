namespace Dabu.Core.Security;

public sealed record AuthChallenge(Guid? UserId, string? State, int Attempts);
