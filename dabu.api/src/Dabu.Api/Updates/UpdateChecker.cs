using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Serialization;
using Dabu.Core.Updates;

namespace Dabu.Api.Updates;

public sealed class UpdateChecker(HttpClient http, IUpdateStatusStore store, TimeProvider time)
{
    public static readonly Uri LatestReleaseUri = new("https://api.github.com/repos/lyfie-org/dabu/releases/latest");

    public async Task CheckAsync(CancellationToken cancellationToken)
    {
        var previous = await store.GetAsync(cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseUri);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("Dabu", null));
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        if (previous?.ETag is { } etag)
        {
            request.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Parse(etag));
        }

        using var response = await http.SendAsync(request, cancellationToken);
        var checkedAt = time.GetUtcNow();
        var status = response.StatusCode switch
        {
            HttpStatusCode.NotModified => previous! with { CheckedAt = checkedAt },
            HttpStatusCode.NotFound => new UpdateStatus(null, null, checkedAt),
            _ => new UpdateStatus(await LatestVersionAsync(response, cancellationToken), response.Headers.ETag?.ToString(), checkedAt),
        };
        await store.SaveAsync(status, cancellationToken);
    }

    public static bool IsNewer(string? latest, string current) =>
        latest is not null && Version.TryParse(Numeric(latest), out var latestVersion)
            && Version.TryParse(Numeric(current), out var currentVersion)
            && latestVersion > currentVersion;

    private static async Task<string> LatestVersionAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        response.EnsureSuccessStatusCode();
        var release = await response.Content.ReadFromJsonAsync<Release>(cancellationToken)
            ?? throw new InvalidOperationException("GitHub answered with an empty release.");
        return release.TagName.TrimStart('v');
    }

    private static string Numeric(string version) => version.TrimStart('v').Split('-')[0];

    private sealed record Release([property: JsonPropertyName("tag_name")] string TagName);
}
