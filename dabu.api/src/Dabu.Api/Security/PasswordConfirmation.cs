using Dabu.Core.Users;
using Microsoft.AspNetCore.Identity;

namespace Dabu.Api.Security;

public sealed class PasswordConfirmation(IPasswordHasher<User> hasher)
{
    public static IResult Refused { get; } =
        Results.Problem("That password is not right.", statusCode: StatusCodes.Status403Forbidden);

    public bool Matches(User user, string password) =>
        hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;
}
