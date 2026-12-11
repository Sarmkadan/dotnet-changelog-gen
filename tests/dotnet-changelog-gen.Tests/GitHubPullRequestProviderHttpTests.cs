using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace DotnetChangelogGen.Tests;

public sealed class GitHubPullRequestProviderHttpTests
{
    private const string Owner = "acme";
    private const string Repository = "widgets";
    private const string Sha = "abcdef1234";
    private const string Token = "test-token-not-real";

    [Fact]
    public async Task GetPullRequestsAsync_SendsGetToCommitPullsEndpoint()
    {
        var handler = new RecordingHandler(Respond(HttpStatusCode.OK, "[]"));
        using var client = new HttpClient(handler);
        var provider = new GitHubPullRequestProvider(client, Owner, Repository);

        await provider.GetPullRequestsAsync(new[] { Sha });

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://api.github.com/repos/acme/widgets/commits/abcdef1234/pulls"), request.Uri);
    }

    [Fact]
    public async Task GetPullRequestsAsync_SendsGitHubHeaders()
    {
        var handler = new RecordingHandler(Respond(HttpStatusCode.OK, "[]"));
        using var client = new HttpClient(handler);
        var provider = new GitHubPullRequestProvider(client, Owner, Repository);

        await provider.GetPullRequestsAsync(new[] { Sha });

        var request = Assert.Single(handler.Requests);
        Assert.Contains("application/vnd.github+json", request.Headers["Accept"]);
        Assert.Contains("dotnet-changelog-gen", request.Headers["User-Agent"]);
        Assert.Equal(new[] { "2022-11-28" }, request.Headers["X-GitHub-Api-Version"]);
    }

    [Fact]
    public async Task GetPullRequestsAsync_WithToken_SendsBearerAuthorization()
    {
        var handler = new RecordingHandler(Respond(HttpStatusCode.OK, "[]"));
        using var client = new HttpClient(handler);
        var provider = new GitHubPullRequestProvider(client, Owner, Repository, Token);

        await provider.GetPullRequestsAsync(new[] { Sha });

        var request = Assert.Single(handler.Requests);
        Assert.Equal("Bearer", request.AuthorizationScheme);
        Assert.Equal(Token, request.AuthorizationParameter);
    }

    [Fact]
    public async Task GetPullRequestsAsync_WithoutToken_SendsNoAuthorization()
    {
        var handler = new RecordingHandler(Respond(HttpStatusCode.OK, "[]"));
        using var client = new HttpClient(handler);
        var provider = new GitHubPullRequestProvider(client, Owner, Repository);

        await provider.GetPullRequestsAsync(new[] { Sha });

        var request = Assert.Single(handler.Requests);
        Assert.Null(request.AuthorizationScheme);
        Assert.False(request.Headers.ContainsKey("Authorization"));
    }

    [Fact]
    public async Task GetPullRequestsAsync_PullRequestPayload_MapsAllFields()
    {
        var body = PullRequestArray(
            number: 142,
            title: "Expose bulk export",
            login: "vzaiets",
            htmlUrl: "https://github.com/acme/widgets/pull/142",
            labels: new[] { "feature", "api" });
        using var client = new HttpClient(new RecordingHandler(Respond(HttpStatusCode.OK, body)));
        var provider = new GitHubPullRequestProvider(client, Owner, Repository);

        var result = await provider.GetPullRequestsAsync(new[] { Sha });

        var pr = result[Sha];
        Assert.Equal(142, pr.Number);
        Assert.Equal("Expose bulk export", pr.Title);
        Assert.Equal("vzaiets", pr.Author);
        Assert.Equal(new Uri("https://github.com/acme/widgets/pull/142"), pr.Url);
        Assert.Equal(new[] { "feature", "api" }, pr.Labels);
    }

    [Fact]
    public async Task GetPullRequestsAsync_404_OmitsShaFromResult()
    {
        using var client = new HttpClient(new RecordingHandler(Respond(HttpStatusCode.NotFound, "{\"message\":\"Not Found\"}")));
        var provider = new GitHubPullRequestProvider(client, Owner, Repository);

        var result = await provider.GetPullRequestsAsync(new[] { Sha });

        Assert.Empty(result);
        Assert.False(result.ContainsKey(Sha));
    }

    [Fact]
    public async Task GetPullRequestsAsync_EmptyArray_OmitsShaFromResult()
    {
        using var client = new HttpClient(new RecordingHandler(Respond(HttpStatusCode.OK, "[]")));
        var provider = new GitHubPullRequestProvider(client, Owner, Repository);

        var result = await provider.GetPullRequestsAsync(new[] { Sha });

        Assert.Empty(result);
        Assert.False(result.ContainsKey(Sha));
    }

    [Fact]
    public async Task GetPullRequestsAsync_500_ThrowsHttpRequestExceptionWithStatusShaAndBody()
    {
        using var client = new HttpClient(new RecordingHandler(Respond(HttpStatusCode.InternalServerError, "upstream exploded")));
        var provider = new GitHubPullRequestProvider(client, Owner, Repository);

        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => provider.GetPullRequestsAsync(new[] { Sha }));

        Assert.Equal(HttpStatusCode.InternalServerError, ex.StatusCode);
        Assert.Contains(Sha, ex.Message, StringComparison.Ordinal);
        Assert.Contains("upstream exploded", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetPullRequestsAsync_LongErrorBody_SnippetIsCutAt512CharsWithEllipsis()
    {
        var longBody = new string('x', 2_000);
        using var client = new HttpClient(new RecordingHandler(Respond(HttpStatusCode.InternalServerError, longBody)));
        var provider = new GitHubPullRequestProvider(client, Owner, Repository);

        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => provider.GetPullRequestsAsync(new[] { Sha }));

        Assert.EndsWith("...", ex.Message, StringComparison.Ordinal);
        Assert.Equal(512, ex.Message.Count(c => c == 'x'));
        Assert.DoesNotContain(new string('x', 513), ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetPullRequestsAsync_LabelWithoutName_IsSkipped()
    {
        var body = PullRequestArray(labels: new[] { "feature" }, extraLabelJson: "{\"id\":7,\"color\":\"ededed\"}");
        using var client = new HttpClient(new RecordingHandler(Respond(HttpStatusCode.OK, body)));
        var provider = new GitHubPullRequestProvider(client, Owner, Repository);

        var result = await provider.GetPullRequestsAsync(new[] { Sha });

        Assert.Equal(new[] { "feature" }, result[Sha].Labels);
    }

    [Fact]
    public async Task GetPullRequestsAsync_ManyShas_NeverExceedsFourConcurrentRequests()
    {
        var shas = Enumerable.Range(0, 40).Select(i => $"{i:D7}").ToArray();
        var handler = new RecordingHandler(async (_, ct) =>
        {
            await Task.Delay(15, ct);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]") };
        });
        using var client = new HttpClient(handler);
        var provider = new GitHubPullRequestProvider(client, Owner, Repository);

        await provider.GetPullRequestsAsync(shas);

        Assert.Equal(40, handler.Requests.Count);
        Assert.True(handler.PeakInFlight <= 4, $"Peak in-flight requests was {handler.PeakInFlight}.");
        Assert.True(handler.PeakInFlight >= 2, $"Peak in-flight requests was {handler.PeakInFlight}; lookups did not run concurrently.");
    }

    [Fact]
    public async Task GetPullRequestsAsync_ResultKeys_AreTheShasAsPassed()
    {
        var body = PullRequestArray();
        using var client = new HttpClient(new RecordingHandler(Respond(HttpStatusCode.OK, body)));
        var provider = new GitHubPullRequestProvider(client, Owner, Repository);

        var result = await provider.GetPullRequestsAsync(new[] { "ABCDEF1234" });

        var key = Assert.Single(result.Keys);
        Assert.Equal("ABCDEF1234", key);
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Respond(HttpStatusCode status, string body) =>
        (_, _) => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });

    /// <summary>
    /// Builds a JSON array holding one pull request object shaped like GitHub's <c>/commits/{sha}/pulls</c> response.
    /// </summary>
    private static string PullRequestArray(
        int number = 142,
        string title = "Expose bulk export",
        string login = "vzaiets",
        string htmlUrl = "https://github.com/acme/widgets/pull/142",
        string[]? labels = null,
        string? extraLabelJson = null)
    {
        var labelObjects = (labels ?? new[] { "feature" })
            .Select(name => (object)new { name })
            .ToList();

        if (extraLabelJson is not null)
        {
            labelObjects.Add(JsonDocument.Parse(extraLabelJson).RootElement.Clone());
        }

        var pr = new
        {
            number,
            title,
            user = new { login },
            html_url = htmlUrl,
            labels = labelObjects,
        };

        return JsonSerializer.Serialize(new[] { pr });
    }

    /// <summary>
    /// Records every request (method, URI and headers are copied out before the request is disposed) and tracks
    /// how many sends are in flight at once.
    /// </summary>
    private sealed class RecordingHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
        : HttpMessageHandler
    {
        private readonly ConcurrentQueue<CapturedRequest> _requests = new();
        private int _inFlight;
        private int _peakInFlight;

        public IReadOnlyCollection<CapturedRequest> Requests => _requests.ToArray();

        public int PeakInFlight => Volatile.Read(ref _peakInFlight);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            _requests.Enqueue(Capture(request));

            var current = Interlocked.Increment(ref _inFlight);
            UpdatePeak(current);
            try
            {
                return await respond(request, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                Interlocked.Decrement(ref _inFlight);
            }
        }

        private void UpdatePeak(int current)
        {
            int observed;
            do
            {
                observed = Volatile.Read(ref _peakInFlight);
                if (current <= observed)
                {
                    return;
                }
            }
            while (Interlocked.CompareExchange(ref _peakInFlight, current, observed) != observed);
        }

        private static CapturedRequest Capture(HttpRequestMessage request)
        {
            var headers = request.Headers.ToDictionary(
                h => h.Key,
                h => h.Value.ToArray(),
                StringComparer.OrdinalIgnoreCase);

            var authorization = request.Headers.Authorization;

            return new CapturedRequest(
                request.Method,
                request.RequestUri!,
                headers,
                authorization?.Scheme,
                authorization?.Parameter);
        }
    }

    private sealed record CapturedRequest(
        HttpMethod Method,
        Uri Uri,
        IReadOnlyDictionary<string, string[]> Headers,
        string? AuthorizationScheme,
        string? AuthorizationParameter);
}
