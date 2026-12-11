using System.Net;
using System.Net.Http.Headers;
using System.Text;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen.Tests;

public sealed class GitHubPullRequestProviderSelectionTests
{
    private const string Sha = "abcdef1234567890abcdef1234567890abcdef12";
    private const string OtherSha = "1111111111111111111111111111111111111111";

    [Fact]
    public async Task GetPullRequestsAsync_OpenAndMergedPr_PicksMerged()
    {
        var body = $$"""
            [
              {"number": 10, "title": "Open", "merged_at": null, "merge_commit_sha": null,
               "html_url": "https://github.com/acme/widgets/pull/10", "user": {"login": "a"}, "labels": []},
              {"number": 7, "title": "Merged", "merged_at": "2026-01-01T00:00:00Z", "merge_commit_sha": null,
               "html_url": "https://github.com/acme/widgets/pull/7", "user": {"login": "b"}, "labels": []}
            ]
            """;

        var pr = await LookupAsync(body);

        Assert.Equal(7, pr.Number);
    }

    [Fact]
    public async Task GetPullRequestsAsync_TwoMergedPrs_PicksOneWhoseMergeCommitMatches()
    {
        var body = $$"""
            [
              {"number": 5, "title": "Backport", "merged_at": "2026-01-01T00:00:00Z", "merge_commit_sha": "{{OtherSha}}",
               "html_url": "https://github.com/acme/widgets/pull/5", "user": {"login": "a"}, "labels": []},
              {"number": 6, "title": "Original", "merged_at": "2026-01-02T00:00:00Z", "merge_commit_sha": "{{Sha}}",
               "html_url": "https://github.com/acme/widgets/pull/6", "user": {"login": "b"}, "labels": []}
            ]
            """;

        var pr = await LookupAsync(body);

        Assert.Equal(6, pr.Number);
    }

    [Fact]
    public async Task GetPullRequestsAsync_OnlyOpenPr_FallsBackToFirst()
    {
        var body = """
            [
              {"number": 3, "title": "Draft", "merged_at": null, "merge_commit_sha": null,
               "html_url": "https://github.com/acme/widgets/pull/3", "user": {"login": "a"}, "labels": []},
              {"number": 4, "title": "Other", "merged_at": null, "merge_commit_sha": null,
               "html_url": "https://github.com/acme/widgets/pull/4", "user": {"login": "b"}, "labels": []}
            ]
            """;

        var pr = await LookupAsync(body);

        Assert.Equal(3, pr.Number);
        Assert.Equal("Draft", pr.Title);
    }

    [Fact]
    public async Task GetPullRequestsAsync_MissingNumber_ThrowsInvalidDataWithSha()
    {
        var body = """
            [{"title": "No number", "merged_at": null, "html_url": "https://github.com/acme/widgets/pull/1"}]
            """;

        var ex = await Assert.ThrowsAsync<InvalidDataException>(() => LookupAsync(body));

        Assert.Contains(Sha, ex.Message);
    }

    [Fact]
    public async Task GetPullRequestsAsync_RelativeHtmlUrl_ThrowsInvalidDataWithSha()
    {
        var body = """
            [{"number": 1, "title": "Relative", "merged_at": null, "html_url": "/acme/widgets/pull/1"}]
            """;

        var ex = await Assert.ThrowsAsync<InvalidDataException>(() => LookupAsync(body));

        Assert.Contains(Sha, ex.Message);
    }

    [Fact]
    public async Task GetPullRequestsAsync_ArrayOfStrings_ThrowsInvalidDataWithSha()
    {
        var ex = await Assert.ThrowsAsync<InvalidDataException>(() => LookupAsync("""["oops"]"""));

        Assert.Contains(Sha, ex.Message);
    }

    [Fact]
    public async Task GetPullRequestsAsync_NullUser_AuthorIsGhost()
    {
        var body = """
            [{"number": 2, "title": "Deleted account", "merged_at": "2026-01-01T00:00:00Z", "user": null,
              "html_url": "https://github.com/acme/widgets/pull/2", "labels": []}]
            """;

        var pr = await LookupAsync(body);

        Assert.Equal("ghost", pr.Author);
    }

    private static async Task<PullRequestInfo> LookupAsync(string jsonBody)
    {
        using var client = new HttpClient(new JsonStubHandler(jsonBody));
        var provider = new GitHubPullRequestProvider(client, "acme", "widgets");

        var result = await provider.GetPullRequestsAsync([Sha]);

        return result[Sha];
    }

    private sealed class JsonStubHandler(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8)
                {
                    Headers = { ContentType = new MediaTypeHeaderValue("application/json") },
                },
            };

            return Task.FromResult(response);
        }
    }
}
