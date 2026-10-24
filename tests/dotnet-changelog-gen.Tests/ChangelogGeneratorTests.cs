using DotnetChangelogGen;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen.Tests;

public sealed class ChangelogGeneratorTests
{
    [Fact]
    public void Ctor_NullCommitSource_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ChangelogGenerator(null!, new StubParser(), new StubRenderer()));
    }

    [Fact]
    public void Ctor_NullParser_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ChangelogGenerator(new StubCommitSource(), null!, new StubRenderer()));
    }

    [Fact]
    public void Ctor_NullRenderer_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ChangelogGenerator(new StubCommitSource(), new StubParser(), null!));
    }

    [Fact]
    public void DefaultSections_ContainsFeatAndFix()
    {
        Assert.Equal("Added", ChangelogOptions.DefaultSections["feat"]);
        Assert.Equal("Fixed", ChangelogOptions.DefaultSections["fix"]);
    }

    [Fact]
    public async Task GenerateAsync_ReturnsRendererOutput()
    {
        var generator = CreateGenerator(
            new RawCommit("iiiiiii1111", "feat: add thing", "I", DateTimeOffset.UnixEpoch));

        string output = await generator.GenerateAsync(new ChangelogOptions());

        Assert.Equal(StubRenderer.Marker, output);
    }

    [Fact]
    public async Task BuildAsync_SkipsNonConventionalCommits_ByDefault()
    {
        var generator = CreateGenerator(
            new RawCommit("aaaaaaa1111", "feat: add thing", "A", DateTimeOffset.UnixEpoch),
            new RawCommit("bbbbbbb2222", "random message", "B", DateTimeOffset.UnixEpoch));

        ChangelogRelease release = await generator.BuildAsync(new ChangelogOptions());

        ChangelogEntry entry = Assert.Single(Assert.Single(release.Sections).Value);
        Assert.Equal("feat", entry.Commit.Type);
    }

    [Fact]
    public async Task BuildAsync_NonConventionalCommit_ThrowsWithShortShaAndFirstLine()
    {
        var generator = CreateGenerator(
            new RawCommit("cccccccdddd", "not conventional\nsecond line", "C", DateTimeOffset.UnixEpoch));

        var options = new ChangelogOptions { IgnoreNonConventionalCommits = false };

        FormatException ex = await Assert.ThrowsAsync<FormatException>(() => generator.BuildAsync(options));
        Assert.Contains("ccccccc", ex.Message);
        Assert.Contains("not conventional", ex.Message);
        Assert.DoesNotContain("second line", ex.Message);
    }

    [Fact]
    public async Task BuildAsync_WithoutVersion_UnreleasedHasNullDate()
    {
        var generator = CreateGenerator(
            new RawCommit("eeeeeee1111", "fix: thing", "E", DateTimeOffset.UnixEpoch));

        ChangelogRelease release = await generator.BuildAsync(new ChangelogOptions
        {
            ReleaseDate = new DateOnly(2026, 1, 2),
        });

        Assert.Equal("Unreleased", release.Version);
        Assert.Null(release.Date);
    }

    [Fact]
    public async Task BuildAsync_ExplicitVersionWithoutDate_UsesToday()
    {
        var generator = CreateGenerator();

        ChangelogRelease release = await generator.BuildAsync(new ChangelogOptions { Version = "2.0.0" });

        Assert.Equal("2.0.0", release.Version);
        Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow), release.Date);
    }

    [Fact]
    public async Task BuildAsync_InfersVersionFromFromRef()
    {
        var generator = CreateGenerator(
            new RawCommit("fffffff1111", "feat!: drop old api", "F", DateTimeOffset.UnixEpoch));

        ChangelogRelease release = await generator.BuildAsync(new ChangelogOptions { FromRef = "v1.2.3" });

        Assert.Equal("2.0.0", release.Version);
        Assert.Null(release.Date);
        Assert.True(release.HasBreakingChanges);
    }

    [Fact]
    public async Task BuildAsync_AttachesPullRequestsBySha()
    {
        var pr = new PullRequestInfo(42, "Add thing", "dev", new Uri("https://example.com/pull/42"), Array.Empty<string>());
        var provider = new StubPullRequestProvider(new Dictionary<string, PullRequestInfo> { ["gggggggg"] = pr });
        var generator = CreateGenerator(
            provider,
            new RawCommit("gggggggg", "feat: add thing", "G", DateTimeOffset.UnixEpoch),
            new RawCommit("hhhhhhhh", "fix: other", "H", DateTimeOffset.UnixEpoch));

        ChangelogRelease release = await generator.BuildAsync(new ChangelogOptions());

        IReadOnlyList<ChangelogEntry> added = release.Sections.Single(s => s.Key == "Added").Value;
        Assert.Equal(pr, added.Single().PullRequest);
        Assert.Null(release.Sections.Single(s => s.Key == "Fixed").Value.Single().PullRequest);
        Assert.Equal(["gggggggg", "hhhhhhhh"], provider.RequestedShas);
    }

    private static ChangelogGenerator CreateGenerator(params RawCommit[] commits) =>
        CreateGenerator(null, commits);

    private static ChangelogGenerator CreateGenerator(IPullRequestProvider? provider, params RawCommit[] commits) =>
        new(new StubCommitSource(commits), new ConventionalCommitParser(), new StubRenderer(), provider);

    private sealed class StubPullRequestProvider(IReadOnlyDictionary<string, PullRequestInfo> map) : IPullRequestProvider
    {
        public List<string> RequestedShas { get; } = new();

        public Task<IReadOnlyDictionary<string, PullRequestInfo>> GetPullRequestsAsync(
            IReadOnlyCollection<string> commitShas, CancellationToken cancellationToken = default)
        {
            RequestedShas.AddRange(commitShas);
            return Task.FromResult(map);
        }
    }

    private sealed class StubCommitSource(params RawCommit[] commits) : ICommitSource
    {
        public Task<IReadOnlyList<RawCommit>> GetCommitsAsync(
            string repositoryPath, string? fromRef, string toRef, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<RawCommit>>(commits);
        }
    }

    private sealed class StubParser : IConventionalCommitParser
    {
        public bool TryParse(RawCommit commit, out ConventionalCommit? result)
        {
            result = null;
            return false;
        }
    }

    private sealed class StubRenderer : IChangelogRenderer
    {
        public const string Marker = "<rendered>";

        public string Render(ChangelogRelease release, ChangelogOptions options)
        {
            return Marker;
        }
    }
}
