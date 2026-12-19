using System.Net;
using System.Text;
using Dabu.Api.Updates;
using Dabu.Core.Updates;
using Dabu.Tests.Support;

namespace Dabu.Tests;

public sealed class UpdateCheckerTests : IDisposable
{
    private readonly DataServices data = new();
    private readonly FakeGitHub github = new();
    private readonly UpdateChecker checker;

    public UpdateCheckerTests()
    {
        checker = new UpdateChecker(new HttpClient(github), data.Get<IUpdateStatusStore>(), data.Time);
    }

    [Fact]
    public async Task TheRequestCarriesNothingAboutTheServer()
    {
        github.Respond(HttpStatusCode.OK, """{"tag_name":"v0.2.0"}""", "\"abc\"");

        await checker.CheckAsync(Requests.Cancellation);

        var request = Assert.Single(github.Requests);
        Assert.Equal(UpdateChecker.LatestReleaseUri, request.RequestUri);
        Assert.Equal(
            ["Accept", "User-Agent", "X-GitHub-Api-Version"],
            request.Headers.Select(header => header.Key).Order(StringComparer.Ordinal));
        Assert.Equal("Dabu", request.Headers.UserAgent.ToString());
    }

    [Fact]
    public async Task ANewerReleaseIsRecorded()
    {
        github.Respond(HttpStatusCode.OK, """{"tag_name":"v0.2.0"}""", "\"abc\"");

        await checker.CheckAsync(Requests.Cancellation);
        var status = await data.Get<IUpdateStatusStore>().GetAsync(Requests.Cancellation);

        Assert.Equal("0.2.0", status!.LatestVersion);
        Assert.True(UpdateChecker.IsNewer(status.LatestVersion, "0.1.0"));
    }

    [Fact]
    public async Task TheSecondCheckAsksOnlyForChanges()
    {
        github.Respond(HttpStatusCode.OK, """{"tag_name":"v0.2.0"}""", "\"abc\"");
        await checker.CheckAsync(Requests.Cancellation);

        github.Respond(HttpStatusCode.NotModified, "", null);
        await checker.CheckAsync(Requests.Cancellation);
        var status = await data.Get<IUpdateStatusStore>().GetAsync(Requests.Cancellation);

        Assert.Equal("\"abc\"", github.Requests[1].Headers.IfNoneMatch.ToString());
        Assert.Equal("0.2.0", status!.LatestVersion);
    }

    [Fact]
    public async Task NoPublishedReleaseMeansNoUpdate()
    {
        github.Respond(HttpStatusCode.NotFound, "", null);

        await checker.CheckAsync(Requests.Cancellation);
        var status = await data.Get<IUpdateStatusStore>().GetAsync(Requests.Cancellation);

        Assert.Null(status!.LatestVersion);
    }

    [Theory]
    [InlineData("0.2.0", "0.1.0", true)]
    [InlineData("0.1.0", "0.1.0", false)]
    [InlineData("0.1.0", "0.2.0", false)]
    [InlineData("1.0.0-rc.1", "0.9.0", true)]
    [InlineData(null, "0.1.0", false)]
    public void VersionsCompareNumerically(string? latest, string current, bool newer)
    {
        Assert.Equal(newer, UpdateChecker.IsNewer(latest, current));
    }

    public void Dispose() => data.Dispose();

    private sealed class FakeGitHub : HttpMessageHandler
    {
        private (HttpStatusCode Status, string Body, string? ETag) next;

        public List<HttpRequestMessage> Requests { get; } = [];

        public void Respond(HttpStatusCode status, string body, string? etag) => next = (status, body, etag);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            var response = new HttpResponseMessage(next.Status) { Content = new StringContent(next.Body, Encoding.UTF8, "application/json") };
            if (next.ETag is { } etag)
            {
                response.Headers.ETag = System.Net.Http.Headers.EntityTagHeaderValue.Parse(etag);
            }

            return Task.FromResult(response);
        }
    }
}
