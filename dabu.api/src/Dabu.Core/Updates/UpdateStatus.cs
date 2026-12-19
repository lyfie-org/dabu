namespace Dabu.Core.Updates;

public sealed record UpdateStatus(string? LatestVersion, string? ETag, DateTimeOffset CheckedAt);
