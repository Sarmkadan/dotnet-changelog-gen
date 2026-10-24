using DotnetChangelogGen;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen.Tests;

public sealed class MarkdownChangelogRendererGuardTests
{
    private const string FullSha = "a1b2c3d4e5f60718293a4b5c6d7e8f9012345678";

    [Fact]
    public void Render_NullRelease_ThrowsArgumentNullExceptionWithParamName()
    {
        var renderer = new MarkdownChangelogRenderer();

        var ex = Assert.Throws<ArgumentNullException>(() => renderer.Render(null!, new ChangelogOptions()));

        Assert.Equal("release", ex.ParamName);
    }

    [Fact]
    public void Render_NullOptions_ThrowsArgumentNullExceptionWithParamName()
    {
        var renderer = new MarkdownChangelogRenderer();
        var release = CreateRelease("1.0.0", []);

        var ex = Assert.Throws<ArgumentNullException>(() => renderer.Render(release, null!));

        Assert.Equal("options", ex.ParamName);
    }

    [Fact]
    public void Render_NullVersion_ThrowsArgumentExceptionWithParamName()
    {
        var renderer = new MarkdownChangelogRenderer();
        var release = CreateRelease(null!, []);

        var ex = Assert.Throws<ArgumentException>(() => renderer.Render(release, new ChangelogOptions()));

        Assert.Equal("release", ex.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void Render_WhitespaceVersion_ThrowsArgumentExceptionWithParamName(string version)
    {
        var renderer = new MarkdownChangelogRenderer();
        var release = CreateRelease(version, []);

        var ex = Assert.Throws<ArgumentException>(() => renderer.Render(release, new ChangelogOptions()));

        Assert.Equal("release", ex.ParamName);
    }

    [Fact]
    public void Render_NullSections_ThrowsArgumentExceptionWithParamName()
    {
        var renderer = new MarkdownChangelogRenderer();
        var release = new ChangelogRelease("1.0.0", null, null!, HasBreakingChanges: false);

        var ex = Assert.Throws<ArgumentException>(() => renderer.Render(release, new ChangelogOptions()));

        Assert.Equal("release", ex.ParamName);
    }

    [Fact]
    public void Render_IncludeCommitLinksWithoutRepositoryUrl_DoesNotThrow()
    {
        var renderer = new MarkdownChangelogRenderer();
        var release = CreateRelease("1.0.0", [new KeyValuePair<string, IReadOnlyList<ChangelogEntry>>("Added", [CreateEntry()])]);
        var options = new ChangelogOptions { IncludeCommitLinks = true, RepositoryUrl = null };

        var ex = Record.Exception(() => renderer.Render(release, options));

        Assert.Null(ex);
    }

    [Fact]
    public void FormatEntry_NullEntry_ThrowsArgumentNullExceptionWithParamName()
    {
        var renderer = new MarkdownChangelogRenderer();

        var ex = Assert.Throws<ArgumentNullException>(() => renderer.FormatEntry(null!, new ChangelogOptions()));

        Assert.Equal("entry", ex.ParamName);
    }

    [Fact]
    public void FormatEntry_NullOptions_ThrowsArgumentNullExceptionWithParamName()
    {
        var renderer = new MarkdownChangelogRenderer();

        var ex = Assert.Throws<ArgumentNullException>(() => renderer.FormatEntry(CreateEntry(), null!));

        Assert.Equal("options", ex.ParamName);
    }

    [Fact]
    public void FormatEntry_NullCommit_ThrowsArgumentExceptionWithParamName()
    {
        var renderer = new MarkdownChangelogRenderer();
        var entry = new ChangelogEntry(null!, null);

        var ex = Assert.Throws<ArgumentException>(() => renderer.FormatEntry(entry, new ChangelogOptions()));

        Assert.Equal("entry", ex.ParamName);
    }

    private static ChangelogRelease CreateRelease(string version, IReadOnlyList<KeyValuePair<string, IReadOnlyList<ChangelogEntry>>> sections) =>
        new(version, null, sections, HasBreakingChanges: false);

    private static ChangelogEntry CreateEntry() =>
        new(
            new ConventionalCommit(
                FullSha,
                "feat",
                Scope: null,
                Description: "expose endpoint",
                Body: null,
                IsBreaking: false,
                Footers: new Dictionary<string, string>(),
                Author: "Vladyslav Zaiets",
                Date: DateTimeOffset.UnixEpoch),
            PullRequest: null);
}
