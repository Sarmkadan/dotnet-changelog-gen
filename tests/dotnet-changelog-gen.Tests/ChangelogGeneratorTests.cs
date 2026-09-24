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

    private sealed class StubCommitSource : ICommitSource
    {
        public Task<IReadOnlyList<RawCommit>> GetCommitsAsync(
            string repositoryPath, string? fromRef, string toRef, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<RawCommit>>(Array.Empty<RawCommit>());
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
        public string Render(ChangelogRelease release, ChangelogOptions options)
        {
            return string.Empty;
        }
    }
}
