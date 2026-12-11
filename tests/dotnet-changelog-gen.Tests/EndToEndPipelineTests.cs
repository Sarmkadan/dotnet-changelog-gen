using DotnetChangelogGen;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen.Tests;

/// <summary>
/// Runs the real pipeline (in-memory commits, parser, in-memory PR provider, grouper, renderer and file updater)
/// end to end, so that incompatibilities between stages surface here rather than in isolated fakes.
/// </summary>
public sealed class EndToEndPipelineTests
{
    private const string BreakingSha = "a1b2c3d4e5f60718293a4b5c6d7e8f9012345678";
    private const string DarkModeSha = "b2c3d4e5f60718293a4b5c6d7e8f9012345678a1";
    private const string FixSha = "c3d4e5f60718293a4b5c6d7e8f9012345678a1b2";
    private const string PerfSha = "d4e5f60718293a4b5c6d7e8f9012345678a1b2c3";
    private const string ChoreSha = "e5f60718293a4b5c6d7e8f9012345678a1b2c3d4";
    private const string NonConventionalSha = "f60718293a4b5c6d7e8f9012345678a1b2c3d4e5";

    private static readonly DateTimeOffset NewestCommitDate = new(2026, 4, 20, 17, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly ReleaseDate = new(2026, 5, 1);

    // Newest first; each commit is one hour older than the one before it.
    private static readonly RawCommit[] Commits =
    [
        new(BreakingSha, "feat(api)!: drop v1 endpoints", "Ann", NewestCommitDate),
        new(DarkModeSha, "feat(ui): add dark mode", "Ann", NewestCommitDate.AddHours(-1)),
        new(FixSha, "fix: handle empty input\n\nLonger body.\n\nRefs: #12", "Bob", NewestCommitDate.AddHours(-2)),
        new(PerfSha, "perf(db): batch inserts", "Bob", NewestCommitDate.AddHours(-3)),
        new(ChoreSha, "chore: bump deps", "Cy", NewestCommitDate.AddHours(-4)),
        new(NonConventionalSha, "not conventional at all", "Cy", NewestCommitDate.AddHours(-5)),
    ];

    [Fact]
    public async Task GenerateAsync_ExplicitVersion_ProducesFullKeepAChangelogSection()
    {
        var options = new ChangelogOptions
        {
            Version = "2.0.0",
            ReleaseDate = ReleaseDate,
            IncludeCommitLinks = false,
        };

        string output = await CreateGenerator().GenerateAsync(options);

        string expected = """
            ## [2.0.0] - 2026-05-01

            ### Breaking Changes
            - **api:** drop v1 endpoints

            ### Added
            - **ui:** add dark mode ([#42](https://github.com/acme/widgets/pull/42)) @ann

            ### Fixed
            - handle empty input

            ### Performance
            - **db:** batch inserts

            """.ReplaceLineEndings("\n");
        Assert.Equal(expected, output);
    }

    [Fact]
    public async Task GenerateAsync_NoVersionAndNoFromRef_RendersUnreleasedWithoutDate()
    {
        var options = new ChangelogOptions { IncludeCommitLinks = false };

        string output = await CreateGenerator().GenerateAsync(options);

        Assert.Equal("## [Unreleased]", output.Split('\n')[0]);
    }

    [Fact]
    public async Task GenerateAsync_IncludeUnknownTypes_AddsOtherSectionLast()
    {
        var options = new ChangelogOptions
        {
            Version = "2.0.0",
            ReleaseDate = ReleaseDate,
            IncludeCommitLinks = false,
            IncludeUnknownTypes = true,
        };

        string output = await CreateGenerator().GenerateAsync(options);

        string expected = """
            ## [2.0.0] - 2026-05-01

            ### Breaking Changes
            - **api:** drop v1 endpoints

            ### Added
            - **ui:** add dark mode ([#42](https://github.com/acme/widgets/pull/42)) @ann

            ### Fixed
            - handle empty input

            ### Performance
            - **db:** batch inserts

            ### Other
            - bump deps

            """.ReplaceLineEndings("\n");
        Assert.Equal(expected, output);
    }

    [Fact]
    public async Task GenerateAsync_BreakingSectionDisabled_KeepsBreakingCommitUnderAdded()
    {
        var options = new ChangelogOptions
        {
            Version = "2.0.0",
            ReleaseDate = ReleaseDate,
            IncludeCommitLinks = false,
            BreakingChangesSection = null,
        };

        string output = await CreateGenerator().GenerateAsync(options);

        string expected = """
            ## [2.0.0] - 2026-05-01

            ### Added
            - **api:** drop v1 endpoints
            - **ui:** add dark mode ([#42](https://github.com/acme/widgets/pull/42)) @ann

            ### Fixed
            - handle empty input

            ### Performance
            - **db:** batch inserts

            """.ReplaceLineEndings("\n");
        Assert.Equal(expected, output);
    }

    [Fact]
    public async Task GenerateAsync_WithRepositoryUrl_AppendsCommitLinkAfterAuthor()
    {
        var options = new ChangelogOptions
        {
            Version = "2.0.0",
            ReleaseDate = ReleaseDate,
            RepositoryUrl = new Uri("https://github.com/acme/widgets"),
        };

        string output = await CreateGenerator().GenerateAsync(options);

        string expected = $"""
            ## [2.0.0] - 2026-05-01

            ### Breaking Changes
            - **api:** drop v1 endpoints ([{BreakingSha[..7]}](https://github.com/acme/widgets/commit/{BreakingSha}))

            ### Added
            - **ui:** add dark mode ([#42](https://github.com/acme/widgets/pull/42)) @ann ([{DarkModeSha[..7]}](https://github.com/acme/widgets/commit/{DarkModeSha}))

            ### Fixed
            - handle empty input ([{FixSha[..7]}](https://github.com/acme/widgets/commit/{FixSha}))

            ### Performance
            - **db:** batch inserts ([{PerfSha[..7]}](https://github.com/acme/widgets/commit/{PerfSha}))

            """.ReplaceLineEndings("\n");
        Assert.Equal(expected, output);
    }

    [Fact]
    public async Task GenerateAsync_StrictMode_ThrowsNamingTheNonConventionalCommit()
    {
        var options = new ChangelogOptions
        {
            Version = "2.0.0",
            ReleaseDate = ReleaseDate,
            IncludeCommitLinks = false,
            IgnoreNonConventionalCommits = false,
        };

        FormatException ex = await Assert.ThrowsAsync<FormatException>(
            () => CreateGenerator().GenerateAsync(options));

        Assert.Contains(NonConventionalSha[..7], ex.Message);
        Assert.Contains("not conventional at all", ex.Message);
    }

    [Fact]
    public async Task BuildAsync_ReportsBreakingChangesAndSectionCounts()
    {
        var options = new ChangelogOptions
        {
            Version = "2.0.0",
            ReleaseDate = ReleaseDate,
            IncludeCommitLinks = false,
        };

        ChangelogRelease release = await CreateGenerator().BuildAsync(options);

        Assert.True(release.HasBreakingChanges);
        Assert.Equal(4, release.Sections.Count);
        Assert.All(release.Sections, section => Assert.Single(section.Value));
    }

    [Fact]
    public async Task GenerateThenInsert_IntoEmptyFile_ThenAgain_IsIdempotent()
    {
        var options = new ChangelogOptions
        {
            Version = "2.0.0",
            ReleaseDate = ReleaseDate,
            IncludeCommitLinks = false,
        };
        string markdown = await CreateGenerator().GenerateAsync(options);

        string first = ChangelogFileUpdater.Insert(string.Empty, markdown);
        Assert.StartsWith("# Changelog\n\n## [2.0.0]", first, StringComparison.Ordinal);

        string second = ChangelogFileUpdater.Insert(first, markdown);
        Assert.Equal(first, second);
    }

    [Fact]
    public async Task GenerateThenInsert_NewerVersion_GoesAboveOlder()
    {
        var generator = CreateGenerator();
        var olderOptions = new ChangelogOptions
        {
            Version = "2.0.0",
            ReleaseDate = ReleaseDate,
            IncludeCommitLinks = false,
        };
        var newerOptions = new ChangelogOptions
        {
            Version = "2.1.0",
            ReleaseDate = ReleaseDate,
            IncludeCommitLinks = false,
        };

        string older = await generator.GenerateAsync(olderOptions);
        string newer = await generator.GenerateAsync(newerOptions);

        string changelog = ChangelogFileUpdater.Insert(ChangelogFileUpdater.Insert(string.Empty, older), newer);

        Assert.True(changelog.IndexOf("## [2.1.0]", StringComparison.Ordinal)
            < changelog.IndexOf("## [2.0.0]", StringComparison.Ordinal));
        Assert.Equal(1, CountOccurrences(changelog, "## [2.1.0]"));
        Assert.Equal(1, CountOccurrences(changelog, "## [2.0.0]"));
    }

    private static ChangelogGenerator CreateGenerator()
    {
        var pullRequests = new InMemoryPullRequestProvider(new Dictionary<string, PullRequestInfo>
        {
            [DarkModeSha] = new PullRequestInfo(
                42,
                "Add dark mode",
                "ann",
                new Uri("https://github.com/acme/widgets/pull/42"),
                new[] { "ui" }),
        });

        return new ChangelogGenerator(
            new InMemoryCommitSource(Commits),
            new ConventionalCommitParser(),
            new MarkdownChangelogRenderer(),
            pullRequests);
    }

    private static int CountOccurrences(string text, string value) => text.Split(value).Length - 1;
}
