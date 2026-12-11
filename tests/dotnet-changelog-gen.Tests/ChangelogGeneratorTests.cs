using DotnetChangelogGen;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen.Tests;

public sealed class ChangelogGeneratorTests
{
    [Fact]
    public void Ctor_NullCommitSource_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ChangelogGenerator(null!, new FakeParser(), new FakeRenderer()));
    }

    [Fact]
    public void Ctor_NullParser_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ChangelogGenerator(new FakeCommitSource(), null!, new FakeRenderer()));
    }

    [Fact]
    public void Ctor_NullRenderer_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ChangelogGenerator(new FakeCommitSource(), new FakeParser(), null!));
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

        Assert.Equal(FakeRenderer.Marker, output);
    }

    [Fact]
    public async Task GenerateAsync_PassesBuiltReleaseToRenderer()
    {
        var renderer = new FakeRenderer();
        var generator = CreateGenerator(null, renderer,
            new RawCommit("jjjjjjj1111", "feat: add thing", "J", DateTimeOffset.UnixEpoch));

        string output = await generator.GenerateAsync(new ChangelogOptions { Version = "1.0.0" });

        Assert.Equal(FakeRenderer.Marker, output);
        ChangelogRelease rendered = Assert.Single(renderer.Rendered);
        Assert.Equal("1.0.0", rendered.Version);
        ChangelogEntry entry = Assert.Single(Assert.Single(rendered.Sections).Value);
        Assert.Equal("feat", entry.Commit.Type);
    }

    [Fact]
    public async Task BuildAsync_EmptyCommitList_ReturnsEmptyUnreleasedRelease()
    {
        var provider = new FakePullRequestProvider(new Dictionary<string, PullRequestInfo>());
        var generator = CreateGenerator(provider);

        ChangelogRelease release = await generator.BuildAsync(new ChangelogOptions());

        Assert.Empty(release.Sections);
        Assert.Equal("Unreleased", release.Version);
        Assert.Null(release.Date);
        Assert.False(release.HasBreakingChanges);
        Assert.Equal(0, provider.CallCount);
    }

    [Fact]
    public async Task BuildAsync_FeatAndFix_SectionsFollowDefaultSectionOrder()
    {
        var generator = CreateGenerator(
            new RawCommit("1111111aaaa", "fix: repair crash", "A", DateTimeOffset.UnixEpoch),
            new RawCommit("2222222bbbb", "feat: add thing", "B", DateTimeOffset.UnixEpoch));

        ChangelogRelease release = await generator.BuildAsync(new ChangelogOptions());

        Assert.Equal(["Added", "Fixed"], release.Sections.Select(s => s.Key));
        Assert.Equal("feat", release.Sections[0].Value.Single().Commit.Type);
        Assert.Equal("fix", release.Sections[1].Value.Single().Commit.Type);
    }

    [Fact]
    public async Task BuildAsync_NonConventionalCommit_OmittedWhenIgnoreFlagIsTrue()
    {
        var generator = CreateGenerator(
            new RawCommit("ddddddd1111", "not conventional", "D", DateTimeOffset.UnixEpoch),
            new RawCommit("eeeeeee2222", "fix: real change", "E", DateTimeOffset.UnixEpoch));

        var options = new ChangelogOptions { IgnoreNonConventionalCommits = true };

        ChangelogRelease release = await generator.BuildAsync(options);

        ChangelogEntry entry = Assert.Single(Assert.Single(release.Sections).Value);
        Assert.Equal("eeeeeee2222", entry.Commit.Sha);
    }

    [Fact]
    public async Task BuildAsync_PullRequestProvider_CalledOnceWithParsedShasOnly()
    {
        var provider = new FakePullRequestProvider(new Dictionary<string, PullRequestInfo>());
        var generator = CreateGenerator(provider,
            new RawCommit("kkkkkkk1111", "feat: one", "K", DateTimeOffset.UnixEpoch),
            new RawCommit("lllllll2222", "chatter", "L", DateTimeOffset.UnixEpoch),
            new RawCommit("mmmmmmm3333", "fix: two", "M", DateTimeOffset.UnixEpoch));

        await generator.BuildAsync(new ChangelogOptions());

        Assert.Equal(1, provider.CallCount);
        Assert.Equal(["kkkkkkk1111", "mmmmmmm3333"], provider.RequestedShas);
    }

    [Fact]
    public async Task BuildAsync_NullPullRequestProvider_LeavesPullRequestsNull()
    {
        var generator = CreateGenerator(
            new RawCommit("nnnnnnn1111", "feat: a", "N", DateTimeOffset.UnixEpoch),
            new RawCommit("ooooooo2222", "fix: b", "O", DateTimeOffset.UnixEpoch));

        ChangelogRelease release = await generator.BuildAsync(new ChangelogOptions());

        IEnumerable<ChangelogEntry> entries = release.Sections.SelectMany(s => s.Value);
        Assert.Equal(2, entries.Count());
        Assert.All(entries, e => Assert.Null(e.PullRequest));
    }

    [Fact]
    public async Task BuildAsync_BreakingCommit_SetsFlagAndGoesUnderBreakingChangesOnly()
    {
        var generator = CreateGenerator(
            new RawCommit("bbbbbbb9999", "feat!: drop legacy api", "P", DateTimeOffset.UnixEpoch));

        ChangelogRelease release = await generator.BuildAsync(new ChangelogOptions());

        Assert.True(release.HasBreakingChanges);
        KeyValuePair<string, IReadOnlyList<ChangelogEntry>> section = Assert.Single(release.Sections);
        Assert.Equal("Breaking Changes", section.Key);
        Assert.Equal("feat", section.Value.Single().Commit.Type);
    }

    [Fact]
    public async Task BuildAsync_ExplicitVersionAndReleaseDate_CopiedVerbatim()
    {
        var releaseDate = new DateOnly(2025, 3, 14);
        var generator = CreateGenerator(
            new RawCommit("qqqqqqq1111", "fix: thing", "Q", DateTimeOffset.UnixEpoch));

        ChangelogRelease release = await generator.BuildAsync(new ChangelogOptions
        {
            Version = "2.0.0",
            ReleaseDate = releaseDate,
        });

        Assert.Equal("2.0.0", release.Version);
        Assert.Equal(releaseDate, release.Date);
    }

    [Fact]
    public async Task BuildAsync_CancelledToken_ThrowsOperationCanceledException()
    {
        var generator = CreateGenerator(
            new RawCommit("rrrrrrr1111", "feat: add thing", "R", DateTimeOffset.UnixEpoch));
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            generator.BuildAsync(new ChangelogOptions(), cts.Token));
    }

    [Fact]
    public async Task GenerateAsync_CancelledToken_ThrowsOperationCanceledException()
    {
        var generator = CreateGenerator(
            new RawCommit("sssssss1111", "feat: add thing", "S", DateTimeOffset.UnixEpoch));
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            generator.GenerateAsync(new ChangelogOptions(), cts.Token));
    }

    [Fact]
    public async Task BuildAsync_AttachesPullRequestsBySha()
    {
        var pr = new PullRequestInfo(42, "Add thing", "dev", new Uri("https://example.com/pull/42"), Array.Empty<string>());
        var provider = new FakePullRequestProvider(new Dictionary<string, PullRequestInfo> { ["gggggggg"] = pr });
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

        ChangelogRelease release = await generator.BuildAsync(new ChangelogOptions());

        Assert.Equal("Unreleased", release.Version);
        Assert.Null(release.Date);
    }

    [Fact]
    public async Task BuildAsync_InvalidOptions_ThrowsBeforeReadingCommits()
    {
        var provider = new FakePullRequestProvider(new Dictionary<string, PullRequestInfo>());
        var generator = CreateGenerator(provider,
            new RawCommit("kkkkkkk1111", "feat: add thing", "K", DateTimeOffset.UnixEpoch));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            generator.BuildAsync(new ChangelogOptions { ReleaseDate = new DateOnly(2026, 1, 2) }));

        Assert.Equal(0, provider.CallCount);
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
    public async Task BuildAsync_SquashSuffixMatchingResolvedPr_IsStripped()
    {
        var provider = new FakePullRequestProvider(new Dictionary<string, PullRequestInfo> { ["sqsqsqs1111"] = PullRequest(142) });
        var generator = CreateGenerator(provider,
            new RawCommit("sqsqsqs1111", "feat(api): expose bulk export endpoint (#142)", "S", DateTimeOffset.UnixEpoch));

        ChangelogRelease release = await generator.BuildAsync(new ChangelogOptions());

        ChangelogEntry entry = Assert.Single(Assert.Single(release.Sections).Value);
        Assert.Equal("expose bulk export endpoint", entry.Commit.Description);
    }

    [Fact]
    public async Task GenerateAsync_SquashSuffix_RendersPrReferenceOnce()
    {
        var provider = new FakePullRequestProvider(new Dictionary<string, PullRequestInfo> { ["sqsqsqs2222"] = PullRequest(142) });
        var generator = new ChangelogGenerator(
            new FakeCommitSource(new RawCommit("sqsqsqs2222", "feat(api): expose bulk export endpoint (#142)", "S", DateTimeOffset.UnixEpoch)),
            new ConventionalCommitParser(),
            new MarkdownChangelogRenderer(),
            provider);

        string output = await generator.GenerateAsync(new ChangelogOptions());

        string line = Assert.Single(output.Split('\n', StringSplitOptions.RemoveEmptyEntries), l => l.StartsWith("- ", StringComparison.Ordinal));
        Assert.Contains("[#142](https://github.com/acme/widgets/pull/142)", line);
        Assert.DoesNotContain("(#142) (", line);
        // "142" appears once in the link text and once in the URL, and nowhere else.
        Assert.Equal(2, CountOccurrences(line, "142"));
    }

    [Fact]
    public async Task BuildAsync_SuffixWithDifferentNumber_IsKept()
    {
        var provider = new FakePullRequestProvider(new Dictionary<string, PullRequestInfo> { ["sqsqsqs3333"] = PullRequest(142) });
        var generator = CreateGenerator(provider,
            new RawCommit("sqsqsqs3333", "feat: expose bulk export endpoint (#99)", "S", DateTimeOffset.UnixEpoch));

        ChangelogRelease release = await generator.BuildAsync(new ChangelogOptions());

        ChangelogEntry entry = Assert.Single(Assert.Single(release.Sections).Value);
        Assert.Equal("expose bulk export endpoint (#99)", entry.Commit.Description);
    }

    [Fact]
    public async Task BuildAsync_NoPullRequestResolved_SuffixIsKept()
    {
        var provider = new FakePullRequestProvider(new Dictionary<string, PullRequestInfo>());
        var generator = CreateGenerator(provider,
            new RawCommit("sqsqsqs4444", "feat: expose bulk export endpoint (#142)", "S", DateTimeOffset.UnixEpoch));

        ChangelogRelease release = await generator.BuildAsync(new ChangelogOptions());

        ChangelogEntry entry = Assert.Single(Assert.Single(release.Sections).Value);
        Assert.Equal("expose bulk export endpoint (#142)", entry.Commit.Description);
    }

    [Fact]
    public async Task BuildAsync_PullRequestLinksDisabled_SuffixIsKept()
    {
        var provider = new FakePullRequestProvider(new Dictionary<string, PullRequestInfo> { ["sqsqsqs5555"] = PullRequest(142) });
        var generator = CreateGenerator(provider,
            new RawCommit("sqsqsqs5555", "feat: expose bulk export endpoint (#142)", "S", DateTimeOffset.UnixEpoch));

        ChangelogRelease release = await generator.BuildAsync(new ChangelogOptions { IncludePullRequestLinks = false });

        ChangelogEntry entry = Assert.Single(Assert.Single(release.Sections).Value);
        Assert.Equal("expose bulk export endpoint (#142)", entry.Commit.Description);
    }

    [Fact]
    public async Task BuildAsync_DescriptionIsOnlySuffix_IsKept()
    {
        var provider = new FakePullRequestProvider(new Dictionary<string, PullRequestInfo> { ["sqsqsqs6666"] = PullRequest(142) });
        var generator = CreateGenerator(provider,
            new RawCommit("sqsqsqs6666", "fix: (#142)", "S", DateTimeOffset.UnixEpoch));

        ChangelogRelease release = await generator.BuildAsync(new ChangelogOptions());

        ChangelogEntry entry = Assert.Single(Assert.Single(release.Sections).Value);
        Assert.Equal("(#142)", entry.Commit.Description);
    }

    [Fact]
    public async Task BuildAsync_ReferenceInMiddle_IsKept()
    {
        var provider = new FakePullRequestProvider(new Dictionary<string, PullRequestInfo> { ["sqsqsqs7777"] = PullRequest(142) });
        var generator = CreateGenerator(provider,
            new RawCommit("sqsqsqs7777", "fix: revert (#142) partially", "S", DateTimeOffset.UnixEpoch));

        ChangelogRelease release = await generator.BuildAsync(new ChangelogOptions());

        ChangelogEntry entry = Assert.Single(Assert.Single(release.Sections).Value);
        Assert.Equal("revert (#142) partially", entry.Commit.Description);
    }

    private static PullRequestInfo PullRequest(int number) =>
        new(number, "Title", "dev", new Uri($"https://github.com/acme/widgets/pull/{number}"), Array.Empty<string>());

    private static int CountOccurrences(string text, string value)
    {
        int count = 0;
        for (int index = text.IndexOf(value, StringComparison.Ordinal);
             index >= 0;
             index = text.IndexOf(value, index + value.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    private static ChangelogGenerator CreateGenerator(params RawCommit[] commits) =>
        CreateGenerator(null, commits);

    private static ChangelogGenerator CreateGenerator(IPullRequestProvider? provider, params RawCommit[] commits) =>
        CreateGenerator(provider, new FakeRenderer(), commits);

    private static ChangelogGenerator CreateGenerator(
        IPullRequestProvider? provider, IChangelogRenderer renderer, params RawCommit[] commits) =>
        new(new FakeCommitSource(commits), new ConventionalCommitParser(), renderer, provider);

    private sealed class FakePullRequestProvider(IReadOnlyDictionary<string, PullRequestInfo> map) : IPullRequestProvider
    {
        public List<string> RequestedShas { get; } = new();

        public int CallCount { get; private set; }

        public Task<IReadOnlyDictionary<string, PullRequestInfo>> GetPullRequestsAsync(
            IReadOnlyCollection<string> commitShas, CancellationToken cancellationToken = default)
        {
            CallCount++;
            RequestedShas.AddRange(commitShas);
            return Task.FromResult(map);
        }
    }

    private sealed class FakeCommitSource(params RawCommit[] commits) : ICommitSource
    {
        public Task<IReadOnlyList<RawCommit>> GetCommitsAsync(
            string repositoryPath, string? fromRef, string toRef, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<RawCommit>>(commits);
        }
    }

    private sealed class FakeParser : IConventionalCommitParser
    {
        public bool TryParse(RawCommit commit, out ConventionalCommit? result)
        {
            result = null;
            return false;
        }
    }

    private sealed class FakeRenderer : IChangelogRenderer
    {
        public const string Marker = "<rendered>";

        public List<ChangelogRelease> Rendered { get; } = new();

        public string Render(ChangelogRelease release, ChangelogOptions options)
        {
            Rendered.Add(release);
            return Marker;
        }
    }
}
