namespace Dabu.Core.Users;

public sealed record User(
    Guid Id,
    Guid HouseholdId,
    string UserName,
    string DisplayName,
    string PasswordHash,
    UserRole Role,
    DateTimeOffset CreatedAt,
    DateTimeOffset? DisabledAt);
