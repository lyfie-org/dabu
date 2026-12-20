using Microsoft.Net.Http.Headers;

namespace Dabu.Api.Ledger;

public static class Revisions
{
    public static IResult Required { get; } = Results.Problem(
        "Send the revision you are changing in an If-Match header.",
        statusCode: StatusCodes.Status428PreconditionRequired);

    public static IResult Stale { get; } = Results.Problem(
        "Someone changed this entry since you loaded it. Load it again and retry.",
        statusCode: StatusCodes.Status412PreconditionFailed);

    public static int? FromIfMatch(HttpRequest request)
    {
        var value = request.Headers[HeaderNames.IfMatch].ToString().Trim().Trim('"');
        return int.TryParse(value, out var revision) ? revision : null;
    }

    public static void Tag(HttpResponse response, int revision) => response.Headers.ETag = $"\"{revision}\"";
}
