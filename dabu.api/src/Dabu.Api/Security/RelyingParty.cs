using Fido2NetLib;

namespace Dabu.Api.Security;

public static class RelyingParty
{
    public static IResult Unavailable { get; } = Results.Problem(
        "Passkeys need a secure connection. Open Dabu through an https:// address to add or use a passkey.",
        statusCode: StatusCodes.Status400BadRequest);

    public static bool IsAvailable(HttpRequest request) => request.IsHttps || request.Host.Host == "localhost";

    public static Fido2 For(HttpRequest request) => new(new Fido2Configuration
    {
        RPID = request.Host.Host,
        RPName = "Dabu",
        Origins = new HashSet<string> { $"{request.Scheme}://{request.Host}" },
    });
}
