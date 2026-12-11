using System.Net;

namespace DotnetChangelogGen.Tests;

public sealed class GitHubPullRequestProviderBaseAddressTests
{
    private const string Owner = "acme";
    private const string Repository = "widgets";
    private const string Sha = "abcdef1";

    [Fact]
    public async Task Constructor_BaseAddressWithoutTrailingSlash_RequestsKeepApiPrefix()
    {
        var handler = new RecordingHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://ghe.example.com/api/v3") };
        var provider = new GitHubPullRequestProvider(client, Owner, Repository);

        await provider.GetPullRequestsAsync([Sha]);

        Assert.Equal(
            "https://ghe.example.com/api/v3/repos/acme/widgets/commits/abcdef1/pulls",
            Assert.Single(handler.RequestedUris));
    }

    [Fact]
    public void Constructor_BaseAddressWithTrailingSlash_IsLeftUnchanged()
    {
        var baseAddress = new Uri("https://ghe.example.com/api/v3/");
        using var client = new HttpClient(new RecordingHandler()) { BaseAddress = baseAddress };

        _ = new GitHubPullRequestProvider(client, Owner, Repository);

        Assert.Same(baseAddress, client.BaseAddress);
    }

    [Fact]
    public async Task Constructor_NullBaseAddress_UsesApiGitHubCom()
    {
        var handler = new RecordingHandler();
        using var client = new HttpClient(handler);
        var provider = new GitHubPullRequestProvider(client, Owner, Repository);

        await provider.GetPullRequestsAsync([Sha]);

        Assert.Equal(
            "https://api.github.com/repos/acme/widgets/commits/abcdef1/pulls",
            Assert.Single(handler.RequestedUris));
    }

    [Fact]
    public async Task Constructor_BaseAddressWithPort_PreservesPort()
    {
        var handler = new RecordingHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:8080/api/v3") };
        var provider = new GitHubPullRequestProvider(client, Owner, Repository);

        await provider.GetPullRequestsAsync([Sha]);

        Assert.StartsWith("http://localhost:8080/api/v3/repos/", Assert.Single(handler.RequestedUris));
    }

    [Fact]
    public void Constructor_NonHttpBaseAddress_ThrowsArgumentException()
    {
        using var client = new HttpClient(new RecordingHandler()) { BaseAddress = new Uri("ftp://example.com/") };

        var ex = Assert.Throws<ArgumentException>(() => new GitHubPullRequestProvider(client, Owner, Repository));

        Assert.Equal("httpClient", ex.ParamName);
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        private readonly List<string> _requestedUris = [];

        public IReadOnlyList<string> RequestedUris => _requestedUris;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            _requestedUris.Add(request.RequestUri!.ToString());

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("[]"),
            });
        }
    }
}
