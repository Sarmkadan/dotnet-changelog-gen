using DotnetChangelogGen.Models;

namespace DotnetChangelogGen.Tests;

public sealed class InMemoryPullRequestProviderTests
{
    private const string FullSha = "3f2a9c1e8b7d6a5f4e3d2c1b0a9f8e7d6c5b4a39";

    [Fact]
    public async Task GetPullRequestsAsync_ExactSha_ReturnsPr()
    {
        var pr = PullRequest(1);
        var provider = new InMemoryPullRequestProvider(new Dictionary<string, PullRequestInfo> { [FullSha] = pr });

        var result = await provider.GetPullRequestsAsync([FullSha]);

        Assert.Equal(pr, result[FullSha]);
    }

    [Fact]
    public async Task GetPullRequestsAsync_RequestShortStoredFull_ReturnsPr()
    {
        var pr = PullRequest(1);
        var provider = new InMemoryPullRequestProvider(new Dictionary<string, PullRequestInfo> { [FullSha] = pr });

        var result = await provider.GetPullRequestsAsync(["3f2a9c1"]);

        Assert.Equal(pr, result["3f2a9c1"]);
    }

    [Fact]
    public async Task GetPullRequestsAsync_RequestFullStoredShort_ReturnsPrKeyedByRequestedSha()
    {
        var pr = PullRequest(1);
        var provider = new InMemoryPullRequestProvider(new Dictionary<string, PullRequestInfo> { ["3f2a9c1"] = pr });

        var result = await provider.GetPullRequestsAsync([FullSha]);

        Assert.Equal(pr, Assert.Single(result).Value);
        Assert.True(result.ContainsKey(FullSha));
    }

    [Fact]
    public async Task GetPullRequestsAsync_CaseDiffers_StillMatches()
    {
        var pr = PullRequest(1);
        var provider = new InMemoryPullRequestProvider(new Dictionary<string, PullRequestInfo> { ["ABCDEF1"] = pr });

        var result = await provider.GetPullRequestsAsync(["abcdef1234"]);

        Assert.Equal(pr, result["abcdef1234"]);
    }

    [Fact]
    public async Task GetPullRequestsAsync_TwoStoredKeysMatchRequest_ThrowsAmbiguous()
    {
        var provider = new InMemoryPullRequestProvider(new Dictionary<string, PullRequestInfo>
        {
            ["abcdef1"] = PullRequest(1),
            ["abcdef12"] = PullRequest(2),
        });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => provider.GetPullRequestsAsync(["abcdef123456"]));

        Assert.Contains("Ambiguous short SHA 'abcdef123456'", ex.Message);
    }

    [Fact]
    public async Task GetPullRequestsAsync_ShortKeyBelowSevenChars_OnlyMatchesExactly()
    {
        var pr = PullRequest(1);
        var provider = new InMemoryPullRequestProvider(new Dictionary<string, PullRequestInfo> { ["abc"] = pr });

        var longer = await provider.GetPullRequestsAsync(["abcdef1234"]);
        var exact = await provider.GetPullRequestsAsync(["abc"]);

        Assert.Empty(longer);
        Assert.Equal(pr, exact["abc"]);
    }

    [Fact]
    public async Task GetPullRequestsAsync_UnknownSha_IsOmitted()
    {
        var provider = new InMemoryPullRequestProvider(new Dictionary<string, PullRequestInfo> { [FullSha] = PullRequest(1) });

        var result = await provider.GetPullRequestsAsync(["0000000ffff"]);

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetPullRequestsAsync_NullOrEmptySha_IsSkipped()
    {
        var pr = PullRequest(1);
        var provider = new InMemoryPullRequestProvider(new Dictionary<string, PullRequestInfo> { [FullSha] = pr });

        var result = await provider.GetPullRequestsAsync([null!, "", FullSha]);

        Assert.Equal(pr, Assert.Single(result).Value);
    }

    [Fact]
    public async Task Add_ExistingSha_Overwrites()
    {
        var provider = new InMemoryPullRequestProvider(new Dictionary<string, PullRequestInfo>());
        var replacement = PullRequest(2);

        provider.Add(FullSha, PullRequest(1)).Add(FullSha, replacement);
        var result = await provider.GetPullRequestsAsync([FullSha]);

        Assert.Equal(replacement, Assert.Single(result).Value);
    }

    [Fact]
    public void Add_ReturnsSameInstanceForChaining()
    {
        var provider = new InMemoryPullRequestProvider(new Dictionary<string, PullRequestInfo>());

        var returned = provider.Add(FullSha, PullRequest(1));

        Assert.Same(provider, returned);
    }

    [Fact]
    public async Task GetPullRequestsAsync_CancelledToken_Throws()
    {
        var provider = new InMemoryPullRequestProvider(new Dictionary<string, PullRequestInfo> { [FullSha] = PullRequest(1) });
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => provider.GetPullRequestsAsync([FullSha], cts.Token));
    }

    [Fact]
    public async Task GenerateAsync_ShortShaFixture_AttachesPullRequest()
    {
        var commits = new InMemoryCommitSource([
            new RawCommit(FullSha, "feat: x", "Test Author", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)),
        ]);
        var provider = new InMemoryPullRequestProvider(new Dictionary<string, PullRequestInfo> { ["3f2a9c1"] = PullRequest(1) });
        var generator = new ChangelogGenerator(
            commits, new ConventionalCommitParser(), new MarkdownChangelogRenderer(), provider);

        string output = await generator.GenerateAsync(new ChangelogOptions());

        Assert.Contains("[#1]", output);
    }

    private static PullRequestInfo PullRequest(int number) =>
        new(number, "t", "a", new Uri($"https://example.com/pr/{number}"), Array.Empty<string>());
}
