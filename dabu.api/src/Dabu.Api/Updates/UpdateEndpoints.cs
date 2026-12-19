using Dabu.Api.Hosting;
using Dabu.Core.Updates;

namespace Dabu.Api.Updates;

public static class UpdateEndpoints
{
    public static void MapUpdateEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/updates", GetUpdateStatus);
    }

    private static async Task<UpdateView> GetUpdateStatus(
        IUpdateStatusStore store,
        UpdateCheckSettings settings,
        CancellationToken cancellationToken)
    {
        var status = await store.GetAsync(cancellationToken);
        return new UpdateView(
            AppVersion.Current,
            status?.LatestVersion,
            status?.CheckedAt,
            UpdateChecker.IsNewer(status?.LatestVersion, AppVersion.Current),
            settings.Enabled);
    }

    private sealed record UpdateView(
        string CurrentVersion,
        string? LatestVersion,
        DateTimeOffset? CheckedAt,
        bool UpdateAvailable,
        bool CheckEnabled);
}
