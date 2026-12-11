using System.Net;
using System.Net.Http.Headers;

namespace DotnetChangelogGen.Tests;

public sealed class GitHubPullRequestProviderStatusTests
{
    private const string ValidOwner = "dotnet";
    private const string ValidRepository = "runtime";
    private const string Sha = "abcdef0123456789abcdef0123456789abcdef01";
    private const int FiveMegabytes = 5 * 1024 * 1024;

    [Fact]
    public async Task GetPullRequestsAsync_422UnknownSha_ReturnsEmptyDictionary()
    {
        using var client = new HttpClient(new StubHandler(
            new HttpResponseMessage(HttpStatusCode.UnprocessableEntity)
            {
                Content = new StringContent("""{"message": "No commit found for SHA"}"""),
            }));
        var provider = new GitHubPullRequestProvider(client, ValidOwner, ValidRepository);

        var result = await provider.GetPullRequestsAsync(new[] { Sha });

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetPullRequestsAsync_403WithRemainingZero_ThrowsRateLimitMessageWithResetTime()
    {
        var response = new HttpResponseMessage(HttpStatusCode.Forbidden)
        {
            Content = new StringContent("{}"),
        };
        response.Headers.TryAddWithoutValidation("x-ratelimit-remaining", "0");
        response.Headers.TryAddWithoutValidation("x-ratelimit-reset", "1767225600");

        var ex = await LookupFailureAsync(response);

        Assert.Equal(HttpStatusCode.Forbidden, ex.StatusCode);
        Assert.Contains("rate limit", ex.Message);
        Assert.Contains("2026-01-01T00:00:00Z", ex.Message);
        Assert.Contains("Pass a token", ex.Message);
    }

    [Fact]
    public async Task GetPullRequestsAsync_429WithRetryAfter_ThrowsRateLimitMessage()
    {
        var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            Content = new StringContent("{}"),
        };
        response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(120));

        var ex = await LookupFailureAsync(response);

        Assert.Equal(HttpStatusCode.TooManyRequests, ex.StatusCode);
        Assert.Contains("rate limit", ex.Message);
    }

    [Fact]
    public async Task GetPullRequestsAsync_RateLimitedWithToken_OmitsTokenHint()
    {
        var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            Content = new StringContent("{}"),
        };
        response.Headers.TryAddWithoutValidation("x-ratelimit-remaining", "0");

        var ex = await LookupFailureAsync(response, token: "t");

        Assert.Contains("rate limit", ex.Message);
        Assert.DoesNotContain("Pass a token", ex.Message);
    }

    [Fact]
    public async Task GetPullRequestsAsync_403WithoutRateLimitHeaders_KeepsGenericMessage()
    {
        var response = new HttpResponseMessage(HttpStatusCode.Forbidden)
        {
            Content = new StringContent("{\"message\": \"Resource not accessible by integration\"}"),
        };

        var ex = await LookupFailureAsync(response);

        Assert.Equal(HttpStatusCode.Forbidden, ex.StatusCode);
        Assert.Contains("returned 403", ex.Message);
    }

    [Fact]
    public async Task GetPullRequestsAsync_HugeErrorBody_MessageIsBounded()
    {
        var body = new byte[FiveMegabytes];
        Array.Fill(body, (byte)'x');
        var response = new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new ByteArrayContent(body),
        };

        var ex = await LookupFailureAsync(response);

        Assert.True(ex.Message.Length < 700, $"Message length was {ex.Message.Length}.");
    }

    private static async Task<HttpRequestException> LookupFailureAsync(HttpResponseMessage response, string? token = null)
    {
        using var client = new HttpClient(new StubHandler(response));
        var provider = new GitHubPullRequestProvider(client, ValidOwner, ValidRepository, token);

        return await Assert.ThrowsAsync<HttpRequestException>(() => provider.GetPullRequestsAsync(new[] { Sha }));
    }

    private sealed class StubHandler(HttpResponseMessage response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(response);
        }
    }
}
