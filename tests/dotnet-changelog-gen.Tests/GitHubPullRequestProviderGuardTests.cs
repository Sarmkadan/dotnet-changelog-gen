using System.Net;

namespace DotnetChangelogGen.Tests;

public sealed class GitHubPullRequestProviderGuardTests
{
    private const string ValidOwner = "dotnet";
    private const string ValidRepository = "runtime";

    [Fact]
    public void Constructor_NullHttpClient_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(
            () => new GitHubPullRequestProvider(null!, ValidOwner, ValidRepository));

        Assert.Equal("httpClient", ex.ParamName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_NullOrWhitespaceOwner_ThrowsArgumentExceptionWithParamName(string? owner)
    {
        using var client = new HttpClient(new StubHandler());

        var ex = Assert.ThrowsAny<ArgumentException>(
            () => new GitHubPullRequestProvider(client, owner!, ValidRepository));

        Assert.Equal("owner", ex.ParamName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_NullOrWhitespaceRepository_ThrowsArgumentExceptionWithParamName(string? repository)
    {
        using var client = new HttpClient(new StubHandler());

        var ex = Assert.ThrowsAny<ArgumentException>(
            () => new GitHubPullRequestProvider(client, ValidOwner, repository!));

        Assert.Equal("repository", ex.ParamName);
    }

    [Theory]
    [InlineData("my owner")]
    [InlineData("own/er")]
    [InlineData("own?x=1")]
    [InlineData("own#frag")]
    [InlineData("own%2Fx")]
    [InlineData("own\n")]
    [InlineData("\tname")]
    [InlineData("ünïcode")]
    [InlineData(".")]
    [InlineData("..")]
    public void Constructor_OwnerWithUnsafeCharacters_ThrowsArgumentExceptionWithParamName(string owner)
    {
        using var client = new HttpClient(new StubHandler());

        var ex = Assert.Throws<ArgumentException>(
            () => new GitHubPullRequestProvider(client, owner, ValidRepository));

        Assert.Equal("owner", ex.ParamName);
    }

    [Theory]
    [InlineData("my repo")]
    [InlineData("re/po")]
    [InlineData("repo?x=1")]
    [InlineData("repo#frag")]
    [InlineData("repo%2Fx")]
    [InlineData("repo\n")]
    [InlineData("..")]
    [InlineData(".")]
    public void Constructor_RepositoryWithUnsafeCharacters_ThrowsArgumentExceptionWithParamName(string repository)
    {
        using var client = new HttpClient(new StubHandler());

        var ex = Assert.Throws<ArgumentException>(
            () => new GitHubPullRequestProvider(client, ValidOwner, repository));

        Assert.Equal("repository", ex.ParamName);
    }

    [Theory]
    [InlineData("Sarmkadan", "dotnet-changelog_gen.Tests")]
    [InlineData("a", "b")]
    [InlineData("org.name-1", "repo_2.x")]
    public void Constructor_OwnerAndRepositoryWithAllowedCharacters_DoesNotThrow(string owner, string repository)
    {
        using var client = new HttpClient(new StubHandler());

        var exception = Record.Exception(() => new GitHubPullRequestProvider(client, owner, repository));

        Assert.Null(exception);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void Constructor_WhitespaceToken_ThrowsArgumentExceptionWithParamName(string token)
    {
        using var client = new HttpClient(new StubHandler());

        var ex = Assert.Throws<ArgumentException>(
            () => new GitHubPullRequestProvider(client, ValidOwner, ValidRepository, token));

        Assert.Equal("token", ex.ParamName);
    }

    [Fact]
    public void Constructor_NullToken_DoesNotThrow()
    {
        using var client = new HttpClient(new StubHandler());

        var exception = Record.Exception(() => new GitHubPullRequestProvider(client, ValidOwner, ValidRepository, null));

        Assert.Null(exception);
        Assert.Null(client.DefaultRequestHeaders.Authorization);
    }

    [Fact]
    public void Constructor_RejectedArguments_LeaveHttpClientUntouched()
    {
        using var client = new HttpClient(new StubHandler());

        Assert.Throws<ArgumentException>(() => new GitHubPullRequestProvider(client, "bad/owner", ValidRepository, "token"));

        Assert.Null(client.BaseAddress);
        Assert.False(client.DefaultRequestHeaders.Contains("Accept"));
    }

    [Fact]
    public void GetPullRequestsAsync_NullCommitShas_ThrowsArgumentNullExceptionSynchronously()
    {
        var handler = new StubHandler();
        using var client = new HttpClient(handler);
        var provider = new GitHubPullRequestProvider(client, ValidOwner, ValidRepository);

        // Assert.Throws (not ThrowsAsync) proves the exception is raised before a Task is returned.
        var ex = Assert.Throws<ArgumentNullException>(() => { _ = provider.GetPullRequestsAsync(null!); });

        Assert.Equal("commitShas", ex.ParamName);
        Assert.Equal(0, handler.Calls);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("abcdef")]
    [InlineData("abcdefg")]
    [InlineData("zzzzzzz")]
    [InlineData("0x1234567")]
    [InlineData("abc def1234")]
    [InlineData("1234567 ")]
    [InlineData("../../etc1")]
    [InlineData("abcdef1\n")]
    public void GetPullRequestsAsync_InvalidSha_ThrowsArgumentExceptionIncludingValue(string sha)
    {
        var handler = new StubHandler();
        using var client = new HttpClient(handler);
        var provider = new GitHubPullRequestProvider(client, ValidOwner, ValidRepository);

        var ex = Assert.Throws<ArgumentException>(() => { _ = provider.GetPullRequestsAsync(new[] { sha }); });

        Assert.Equal("commitShas", ex.ParamName);
        Assert.Contains(sha, ex.Message, StringComparison.Ordinal);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public void GetPullRequestsAsync_NullElement_ThrowsArgumentException()
    {
        var handler = new StubHandler();
        using var client = new HttpClient(handler);
        var provider = new GitHubPullRequestProvider(client, ValidOwner, ValidRepository);

        var ex = Assert.Throws<ArgumentException>(() => { _ = provider.GetPullRequestsAsync(new string[] { null! }); });

        Assert.Equal("commitShas", ex.ParamName);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public void GetPullRequestsAsync_TooLongSha_ThrowsArgumentException()
    {
        var handler = new StubHandler();
        using var client = new HttpClient(handler);
        var provider = new GitHubPullRequestProvider(client, ValidOwner, ValidRepository);
        var tooLong = new string('a', 41);

        var ex = Assert.Throws<ArgumentException>(() => { _ = provider.GetPullRequestsAsync(new[] { tooLong }); });

        Assert.Contains(tooLong, ex.Message, StringComparison.Ordinal);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public void GetPullRequestsAsync_OneInvalidShaAmongValid_RejectsWholeCallWithoutRequests()
    {
        var handler = new StubHandler();
        using var client = new HttpClient(handler);
        var provider = new GitHubPullRequestProvider(client, ValidOwner, ValidRepository);

        var ex = Assert.Throws<ArgumentException>(
            () => { _ = provider.GetPullRequestsAsync(new[] { "abcdef1", "not-a-sha" }); });

        Assert.Contains("not-a-sha", ex.Message, StringComparison.Ordinal);
        Assert.Equal(0, handler.Calls);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(40)]
    public async Task GetPullRequestsAsync_ShaAtLengthBoundary_IsAccepted(int length)
    {
        var handler = new StubHandler(_ => EmptyArrayResponse());
        using var client = new HttpClient(handler);
        var provider = new GitHubPullRequestProvider(client, ValidOwner, ValidRepository);

        var result = await provider.GetPullRequestsAsync(new[] { new string('a', length) });

        Assert.Empty(result);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task GetPullRequestsAsync_EmptyCollection_ReturnsEmptyDictionaryWithoutRequest()
    {
        var handler = new StubHandler();
        using var client = new HttpClient(handler);
        var provider = new GitHubPullRequestProvider(client, ValidOwner, ValidRepository);

        var result = await provider.GetPullRequestsAsync(Array.Empty<string>());

        Assert.NotNull(result);
        Assert.Empty(result);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task GetPullRequestsAsync_DuplicateShasDifferingInCase_RequestedOnce()
    {
        var handler = new StubHandler(_ => EmptyArrayResponse());
        using var client = new HttpClient(handler);
        var provider = new GitHubPullRequestProvider(client, ValidOwner, ValidRepository);

        var result = await provider.GetPullRequestsAsync(new[] { "ABCDEF1", "abcdef1", "ABCDEF1", "1234567" });

        Assert.Empty(result);
        Assert.Equal(2, handler.Calls);
    }

    /// <summary>
    /// Fails the test if any request is sent: it counts every call and throws when no responder was supplied.
    /// </summary>
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage>? respond = null) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;

            if (respond is null)
            {
                throw new InvalidOperationException($"Unexpected HTTP request: {request.Method} {request.RequestUri}");
            }

            return Task.FromResult(respond(request));
        }
    }

    private static HttpResponseMessage EmptyArrayResponse() =>
        new(HttpStatusCode.OK) { Content = new StringContent("[]") };
}
