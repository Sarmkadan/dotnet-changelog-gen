using DotnetChangelogGen;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen.Tests;

public sealed class ConventionalCommitParserTests
{
    private static readonly DateTimeOffset Date = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TryParse_HeaderOnly_HasNoBodyOrFooters()
    {
        var parsed = Parse("feat(api)!: add thing");

        Assert.Equal("feat", parsed.Type);
        Assert.Equal("api", parsed.Scope);
        Assert.Equal("add thing", parsed.Description);
        Assert.Null(parsed.Body);
        Assert.Empty(parsed.Footers);
        Assert.True(parsed.IsBreaking);
    }

    [Fact]
    public void TryParse_BodyAndFooters_SplitsCorrectly()
    {
        var parsed = Parse("fix: handle nulls\n\nLong explanation\nover two lines.\n\nRefs: #12\nReviewed-by: Jane Doe");

        Assert.Equal("Long explanation\nover two lines.", parsed.Body);
        Assert.Equal(2, parsed.Footers.Count);
        Assert.Equal("#12", parsed.Footers["Refs"]);
        Assert.Equal("Jane Doe", parsed.Footers["Reviewed-by"]);
        Assert.False(parsed.IsBreaking);
    }

    [Fact]
    public void TryParse_HashSeparatorFooter_StoresValueWithoutHash()
    {
        var parsed = Parse("fix: x\n\nCloses #34");

        Assert.Null(parsed.Body);
        Assert.Equal("34", parsed.Footers["Closes"]);
    }

    [Fact]
    public void TryParse_FooterValueContinuesUntilNextToken()
    {
        var parsed = Parse("fix: x\n\nNotes: first line\nsecond line\nRefs: #1");

        Assert.Equal("first line\nsecond line", parsed.Footers["Notes"]);
        Assert.Equal("#1", parsed.Footers["Refs"]);
    }

    [Theory]
    [InlineData("feat: x\n\nBREAKING CHANGE: api removed")]
    [InlineData("feat: x\n\nBREAKING-CHANGE: api removed")]
    public void TryParse_BreakingChangeFooter_SetsIsBreakingAndNormalizesKey(string message)
    {
        var parsed = Parse(message);

        Assert.True(parsed.IsBreaking);
        Assert.Equal("api removed", parsed.Footers["BREAKING CHANGE"]);
        Assert.False(parsed.Footers.ContainsKey("BREAKING-CHANGE"));
    }

    [Fact]
    public void TryParse_CrLfLineEndings_ParsesLikeLf()
    {
        var parsed = Parse("feat: x\r\n\r\nBody text\r\n\r\nRefs: #5\r\nReviewed-by: Jane");

        Assert.Equal("Body text", parsed.Body);
        Assert.Equal("#5", parsed.Footers["Refs"]);
        Assert.Equal("Jane", parsed.Footers["Reviewed-by"]);
    }

    [Fact]
    public void TryParse_TokensAreCaseSensitive_LastDuplicateWins()
    {
        var parsed = Parse("fix: x\n\nRefs: #1\nrefs: #2\nRefs: #3");

        Assert.Equal("#3", parsed.Footers["Refs"]);
        Assert.Equal("#2", parsed.Footers["refs"]);
    }

    [Fact]
    public void TryParse_MergeCommit_ReturnsFalse()
    {
        var ok = new ConventionalCommitParser().TryParse(
            new RawCommit("sha", "Merge branch 'x'", "a", Date), out var result);

        Assert.False(ok);
        Assert.Null(result);
    }

    private static ConventionalCommit Parse(string message)
    {
        var ok = new ConventionalCommitParser().TryParse(new RawCommit("sha", message, "author", Date), out var result);
        Assert.True(ok);
        return result!;
    }
}
