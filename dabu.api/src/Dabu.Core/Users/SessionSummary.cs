namespace Dabu.Core.Users;

public sealed record SessionSummary(
    string Id,
    string? UserAgent,
    string? Address,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastSeenAt);
