namespace Dabu.Core.Users;

public sealed record User(Guid Id, string UserName, string DisplayName, string PasswordHash, DateTimeOffset CreatedAt);
