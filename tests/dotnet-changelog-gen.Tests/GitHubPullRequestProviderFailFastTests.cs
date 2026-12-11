using System.Net;
using System.Text;

namespace DotnetChangelogGen.Tests;

public sealed class GitHubPullRequestProviderFailFastTests
{
    private const string ValidOwner = "dotnet";
    private const string ValidRepository = "runtime";
    private const int MaxConcurrentRequests = 4;

    [Fact]
    public async Task GetPullRequestsAsync_FirstRequestFails_SendsAtMostMaxConcurrentRequests()
    {
        var handler = new CountingHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent("boom") }));
        using var client = new HttpClient(handler);
        var provider = new GitHubPullRequestProvider(client, ValidOwner, ValidRepository);

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => provider.GetPullRequestsAsync(Shas(50)));

        Assert.Equal(HttpStatusCode.InternalServerError, ex.StatusCode);
        Assert.True(handler.Calls <= MaxConcurrentRequests, $"Expected at most {MaxConcurrentRequests} requests, got {handler.Calls}.");
    }

    [Fact]
    public async Task GetPullRequestsAsync_FailureAfterAsyncDelay_StillThrowsOriginalHttpException()
    {
        var handler = new CountingHandler(async (_, ct) =>
        {
            await Task.Delay(20, ct);
            return new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("rate limited") };
        });
        using var client = new HttpClient(handler);
        var provider = new GitHubPullRequestProvider(client, ValidOwner, ValidRepository);

        // Exact type: a TaskCanceledException from the cancelled siblings must not be what the caller sees.
        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => provider.GetPullRequestsAsync(Shas(50)));

        Assert.Equal(HttpStatusCode.Forbidden, ex.StatusCode);
        Assert.True(handler.Calls <= 2 * MaxConcurrentRequests, $"Expected at most {2 * MaxConcurrentRequests} requests, got {handler.Calls}.");
    }

    [Fact]
    public async Task GetPullRequestsAsync_CallerCancelsMidway_ThrowsOperationCanceled()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new CountingHandler(async (_, ct) =>
        {
            var gate = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration = ct.Register(() => gate.TrySetCanceled(ct));
            started.TrySetResult();
            return await gate.Task;
        });
        using var client = new HttpClient(handler);
        var provider = new GitHubPullRequestProvider(client, ValidOwner, ValidRepository);
        using var cts = new CancellationTokenSource();

        var task = provider.GetPullRequestsAsync(Shas(50), cts.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
    }

    [Fact]
    public async Task GetPullRequestsAsync_AllSucceed_ReturnsEveryPr()
    {
        var handler = new CountingHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """[{"number": 1, "title": "T", "merged_at": null, "merge_commit_sha": null, "html_url": "https://github.com/dotnet/runtime/pull/1", "user": {"login": "a"}, "labels": []}]""",
                    Encoding.UTF8,
                    "application/json"),
            }));
        using var client = new HttpClient(handler);
        var provider = new GitHubPullRequestProvider(client, ValidOwner, ValidRepository);
        var shas = Shas(20);

        var result = await provider.GetPullRequestsAsync(shas);

        Assert.Equal(20, result.Count);
        Assert.Equal(20, handler.Calls);
    }

    private static string[] Shas(int count) =>
        Enumerable.Range(1, count).Select(i => i.ToString("x40")).ToArray();

    /// <summary>
    /// Counts requests that are sent. Like <see cref="HttpClient"/>, a request whose token is already cancelled
    /// is rejected without being counted, so a count reflects what would have reached the network.
    /// </summary>
    private sealed class CountingHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled<HttpResponseMessage>(cancellationToken);
            }

            Interlocked.Increment(ref _calls);
            return respond(request, cancellationToken);
        }
    }
}
