using DotnetChangelogGen;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen.Tests;

public sealed class MarkdownChangelogRendererTests
{
    private const string FullSha = "a1b2c3d4e5f60718293a4b5c6d7e8f9012345678";
    private const string RepositoryUrl = "https://github.com/acme/widgets";

    private static readonly PullRequestInfo PullRequest = new(
        142,
        "Expose bulk export endpoint",
        "alice",
        new Uri("https://github.com/acme/widgets/pull/142"),
        Array.Empty<string>());

    [Fact]
    public void Render_WithDate_EmitsVersionAndDateHeading()
    {
        var release = CreateRelease("1.3.0", new DateOnly(2026, 9, 24), Section("Added", Entry("feat", null, "x")));

        string output = Render(release);

        Assert.Contains("## [1.3.0] - 2026-09-24\n", output);
    }

    [Fact]
    public void Render_WithoutDate_EmitsUnreleasedHeading()
    {
        var release = CreateRelease("Unreleased", null, Section("Added", Entry("feat", null, "x")));

        string output = Render(release);

        Assert.StartsWith("## [Unreleased]\n", output);
        Assert.DoesNotContain(" - ", output.Split('\n')[0]);
    }

    [Fact]
    public void Render_PreservesSectionOrder_AndEmitsHeadings()
    {
        var release = CreateRelease(
            "1.3.0",
            new DateOnly(2026, 9, 24),
            Section("Fixed", Entry("fix", "auth", "refresh token race")),
            Section("Added", Entry("feat", "api", "expose bulk export endpoint")));

        string output = Render(release);

        int fixedIndex = output.IndexOf("### Fixed\n", StringComparison.Ordinal);
        int addedIndex = output.IndexOf("### Added\n", StringComparison.Ordinal);
        Assert.True(fixedIndex >= 0, "Expected a '### Fixed' heading.");
        Assert.True(addedIndex >= 0, "Expected a '### Added' heading.");
        Assert.True(fixedIndex < addedIndex, "Sections must be rendered in the order given.");
    }

    [Fact]
    public void Render_OmitsEmptySections()
    {
        var release = CreateRelease(
            "1.3.0",
            new DateOnly(2026, 9, 24),
            Section("Added", Entry("feat", null, "new thing")),
            Section("Performance"),
            Section("Fixed", Entry("fix", null, "old thing")));

        string output = Render(release);

        Assert.DoesNotContain("### Performance", output);
        Assert.Contains("### Added\n", output);
        Assert.Contains("### Fixed\n", output);
    }

    [Fact]
    public void Render_IncludeScopeTrue_PrefixesBoldScope()
    {
        var release = CreateRelease("1.3.0", new DateOnly(2026, 9, 24), Section("Added", Entry("feat", "api", "expose endpoint")));

        string output = Render(release, new ChangelogOptions { IncludeScope = true });

        Assert.Contains("- **api:** expose endpoint\n", output);
    }

    [Fact]
    public void Render_IncludeScopeFalse_OmitsScope()
    {
        var release = CreateRelease("1.3.0", new DateOnly(2026, 9, 24), Section("Added", Entry("feat", "api", "expose endpoint")));

        string output = Render(release, new ChangelogOptions { IncludeScope = false });

        Assert.DoesNotContain("**api:**", output);
        Assert.Contains("- expose endpoint\n", output);
    }

    [Fact]
    public void FormatEntry_HtmlInDescription_IsEscaped()
    {
        var entry = Entry("feat", null, "add <img src=x onerror=alert(1)>");

        string output = new MarkdownChangelogRenderer().FormatEntry(entry, new ChangelogOptions());

        Assert.Contains("\\<img", output);
        Assert.DoesNotContain("<img", output.Replace("\\<img", string.Empty, StringComparison.Ordinal));
    }

    [Fact]
    public void FormatEntry_ScopeWithAsterisks_IsEscaped()
    {
        var entry = Entry("feat", "a**b", "expose endpoint");

        string output = new MarkdownChangelogRenderer().FormatEntry(entry, new ChangelogOptions { IncludeScope = true });

        Assert.StartsWith("**a\\*\\*b:** ", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_IncludePullRequestLinksTrue_EmitsLinkedReference()
    {
        var release = CreateRelease("1.3.0", new DateOnly(2026, 9, 24), Section("Added", EntryWithPr("feat", null, "expose endpoint", PullRequest)));

        string output = Render(release, new ChangelogOptions { IncludePullRequestLinks = true });

        Assert.Contains("([#142](https://github.com/acme/widgets/pull/142))", output);
    }

    [Fact]
    public void Render_IncludePullRequestLinksFalse_OmitsReference()
    {
        var release = CreateRelease("1.3.0", new DateOnly(2026, 9, 24), Section("Added", EntryWithPr("feat", null, "expose endpoint", PullRequest)));

        string output = Render(release, new ChangelogOptions { IncludePullRequestLinks = false });

        Assert.DoesNotContain("#142", output);
        Assert.Contains("- expose endpoint", output);
    }

    [Fact]
    public void Render_IncludeAuthorsTrue_EmitsAuthorHandle()
    {
        var release = CreateRelease("1.3.0", new DateOnly(2026, 9, 24), Section("Added", EntryWithPr("feat", null, "expose endpoint", PullRequest)));

        string output = Render(release, new ChangelogOptions { IncludeAuthors = true });

        Assert.Contains(" @alice", output);
    }

    [Fact]
    public void Render_IncludeAuthorsFalse_OmitsAuthorHandle()
    {
        var release = CreateRelease("1.3.0", new DateOnly(2026, 9, 24), Section("Added", EntryWithPr("feat", null, "expose endpoint", PullRequest)));

        string output = Render(release, new ChangelogOptions { IncludeAuthors = false });

        Assert.DoesNotContain("@alice", output);
    }

    [Fact]
    public void Render_IncludeCommitLinksWithRepositoryUrl_EmitsShortShaLinkToFullSha()
    {
        var release = CreateRelease("1.3.0", new DateOnly(2026, 9, 24), Section("Added", Entry("feat", null, "expose endpoint")));
        var options = new ChangelogOptions
        {
            IncludeCommitLinks = true,
            RepositoryUrl = new Uri(RepositoryUrl),
        };

        string output = Render(release, options);

        Assert.Contains($"[a1b2c3d]({RepositoryUrl}/commit/{FullSha})", output);
    }

    [Fact]
    public void Render_IncludeCommitLinksWithoutRepositoryUrl_OmitsCommitLink()
    {
        var release = CreateRelease("1.3.0", new DateOnly(2026, 9, 24), Section("Added", Entry("feat", null, "expose endpoint")));
        var options = new ChangelogOptions
        {
            IncludeCommitLinks = true,
            RepositoryUrl = null,
        };

        string output = Render(release, options);

        Assert.DoesNotContain("/commit/", output);
        Assert.DoesNotContain("[a1b2c3d]", output);
    }

    [Fact]
    public void Render_EndsWithSingleTrailingNewline()
    {
        var release = CreateRelease(
            "1.3.0",
            new DateOnly(2026, 9, 24),
            Section("Added", Entry("feat", null, "expose endpoint")),
            Section("Fixed", Entry("fix", null, "refresh race")));

        string output = Render(release);

        Assert.EndsWith("\n", output);
        Assert.False(output.EndsWith("\n\n", StringComparison.Ordinal), "Output must end with exactly one newline.");
    }

    [Fact]
    public void Render_HasNoTrailingWhitespaceOnAnyLine()
    {
        var release = CreateRelease(
            "1.3.0",
            new DateOnly(2026, 9, 24),
            Section("Added", EntryWithPr("feat", "api", "expose endpoint", PullRequest)),
            Section("Fixed", Entry("fix", "auth", "refresh race")));
        var options = new ChangelogOptions
        {
            IncludeCommitLinks = true,
            RepositoryUrl = new Uri(RepositoryUrl),
        };

        string output = Render(release, options);

        foreach (string line in output.Split('\n'))
        {
            Assert.Equal(line.TrimEnd(), line);
        }
    }

    [Fact]
    public void Render_ReadmeSample_MatchesSnapshot()
    {
        var release = CreateRelease(
            "1.3.0",
            new DateOnly(2026, 9, 24),
            Section("Added", EntryWithPr("feat", "api", "expose bulk export endpoint", PullRequest)),
            Section("Fixed", EntryWithPr("fix", "auth", "refresh token race on concurrent requests", PullRequest with { Number = 139, Url = new Uri("https://github.com/acme/widgets/pull/139") })));

        string output = Render(release);

        const string expected = """
            ## [1.3.0] - 2026-09-24

            ### Added
            - **api:** expose bulk export endpoint ([#142](https://github.com/acme/widgets/pull/142)) @alice

            ### Fixed
            - **auth:** refresh token race on concurrent requests ([#139](https://github.com/acme/widgets/pull/139)) @alice

            """;

        Assert.Equal(expected, output);
    }

    private static string Render(ChangelogRelease release, ChangelogOptions? options = null) =>
        new MarkdownChangelogRenderer().Render(release, options ?? new ChangelogOptions());

    private static ChangelogRelease CreateRelease(
        string version,
        DateOnly? date,
        params KeyValuePair<string, IReadOnlyList<ChangelogEntry>>[] sections) =>
        new(version, date, sections, HasBreakingChanges: false);

    private static KeyValuePair<string, IReadOnlyList<ChangelogEntry>> Section(string title, params ChangelogEntry[] entries) =>
        new(title, entries);

    private static ChangelogEntry Entry(string type, string? scope, string description) =>
        EntryWithPr(type, scope, description, null);

    private static ChangelogEntry EntryWithPr(string type, string? scope, string description, PullRequestInfo? pullRequest) =>
        new(
            new ConventionalCommit(
                FullSha,
                type,
                scope,
                description,
                Body: null,
                IsBreaking: false,
                Footers: new Dictionary<string, string>(),
                Author: "Vladyslav Zaiets",
                Date: DateTimeOffset.UnixEpoch),
            pullRequest);
}
