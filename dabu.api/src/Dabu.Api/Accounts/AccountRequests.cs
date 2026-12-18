using System.ComponentModel.DataAnnotations;

namespace Dabu.Api.Accounts;

public sealed record CreateFirstAccountRequest(
    [Required, RegularExpression("^[A-Za-z0-9._-]{3,32}$", ErrorMessage = "Use 3 to 32 letters, digits, dots, dashes or underscores.")]
    string UserName,
    [Required, StringLength(64, MinimumLength = 1)]
    string DisplayName,
    [Required, StringLength(256, MinimumLength = 12, ErrorMessage = "Use at least 12 characters.")]
    string Password);

public sealed record SignInRequest([Required] string UserName, [Required] string Password);

public sealed record SetupStatus(bool Required);

public sealed record CurrentUser(Guid Id, string UserName, string DisplayName);
