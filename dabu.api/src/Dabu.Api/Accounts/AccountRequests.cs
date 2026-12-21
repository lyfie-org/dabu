using System.ComponentModel.DataAnnotations;
using Dabu.Core.Users;

namespace Dabu.Api.Accounts;

public sealed record NewUserRequest(
    [Required, RegularExpression(AccountRules.UserNamePattern, ErrorMessage = AccountRules.UserNameMessage)]
    string UserName,
    [Required, StringLength(64, MinimumLength = 1)]
    string DisplayName,
    [Required, StringLength(256, MinimumLength = 12, ErrorMessage = AccountRules.PasswordMessage)]
    string Password);

public sealed record SignInRequest([Required] string UserName, [Required] string Password);

public sealed record SetupStatus(bool Required);

public sealed record CurrentUser(Guid Id, string UserName, string DisplayName, string Role)
{
    public static CurrentUser From(User user) => new(user.Id, user.UserName, user.DisplayName, user.Role.ToString().ToLowerInvariant());
}

public sealed record HouseholdMember(Guid Id, string UserName, string DisplayName, string Role, bool Disabled)
{
    public static HouseholdMember From(User user) =>
        new(user.Id, user.UserName, user.DisplayName, user.Role.ToString().ToLowerInvariant(), user.DisabledAt is not null);
}

public sealed record HouseholdPerson(Guid Id, string DisplayName, bool You);

public static class AccountRules
{
    public const string UserNamePattern = "^[A-Za-z0-9._-]{3,32}$";
    public const string UserNameMessage = "Use 3 to 32 letters, digits, dots, dashes or underscores.";
    public const string PasswordMessage = "Use at least 12 characters.";
}
