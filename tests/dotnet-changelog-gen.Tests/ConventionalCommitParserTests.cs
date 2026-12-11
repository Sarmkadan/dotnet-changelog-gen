using DotnetChangelogGen;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen.Tests;

public sealed class ConventionalCommitParserTests
{
    private static readonly DateTimeOffset Date = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TryParse_SimpleFeature_ParsesHeader()
    {
        var parsed = Parse("feat: add export");

        Assert.Equal("feat", parsed.Type);
        Assert.Null(parsed.Scope);
        Assert.False(parsed.IsBreaking);
        Assert.Equal("add export", parsed.Description);
        Assert.Null(parsed.Body);
        Assert.Empty(parsed.Footers);
    }

    [Fact]
    public void TryParse_ScopeInParentheses_SetsScope()
    {
        var parsed = Parse("fix(auth): refresh token race");

        Assert.Equal("fix", parsed.Type);
        Assert.Equal("auth", parsed.Scope);
        Assert.Equal("refresh token race", parsed.Description);
    }

    [Fact]
    public void TryParse_BangMarker_SetsIsBreaking()
    {
        var parsed = Parse("feat(api)!: drop v1 endpoints");

        Assert.Equal("api", parsed.Scope);
        Assert.True(parsed.IsBreaking);
        Assert.Equal("drop v1 endpoints", parsed.Description);
    }

    [Fact]
    public void TryParse_UppercaseType_IsNormalizedToLowercase()
    {
        var parsed = Parse("FEAT: x");

        Assert.Equal("feat", parsed.Type);
    }

    [Fact]
    public void TryParse_BodyAndBreakingChangeFooter_SplitsCorrectly()
    {
        var parsed = Parse("feat: rename config\n\nThe config section is now called settings.\n\nBREAKING CHANGE: config renamed");

        Assert.Equal("The config section is now called settings.", parsed.Body);
        Assert.True(parsed.IsBreaking);
        Assert.Equal("config renamed", parsed.Footers["BREAKING CHANGE"]);
    }

    [Fact]
    public void TryParse_TwoFooters_ParsedAsSeparateEntries()
    {
        var parsed = Parse("fix: x\n\nRefs: #12\nReviewed-by: Alice");

        Assert.Equal(2, parsed.Footers.Count);
        Assert.Equal("#12", parsed.Footers["Refs"]);
        Assert.Equal("Alice", parsed.Footers["Reviewed-by"]);
        Assert.Null(parsed.Body);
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
        const string lf = "feat: x\n\nBody text\n\nRefs: #5\nReviewed-by: Jane";
        const string crlf = "feat: x\r\n\r\nBody text\r\n\r\nRefs: #5\r\nReviewed-by: Jane";

        var fromLf = Parse(lf);
        var fromCrLf = Parse(crlf);

        Assert.Equal(fromLf.Body, fromCrLf.Body);
        Assert.Equal(fromLf.Footers, fromCrLf.Footers);
        Assert.Equal("Body text", fromCrLf.Body);
        Assert.Equal("#5", fromCrLf.Footers["Refs"]);
        Assert.Equal("Jane", fromCrLf.Footers["Reviewed-by"]);
    }

    [Fact]
    public void TryParse_TokensAreCaseSensitive_LastDuplicateWins()
    {
        var parsed = Parse("fix: x\n\nRefs: #1\nrefs: #2\nRefs: #3");

        Assert.Equal("#3", parsed.Footers["Refs"]);
        Assert.Equal("#2", parsed.Footers["refs"]);
    }

    [Fact]
    public void TryParse_CopiesShaAuthorAndDate()
    {
        var parsed = Parse("feat: add export");

        Assert.Equal("abc123", parsed.Sha);
        Assert.Equal("Jane Doe", parsed.Author);
        Assert.Equal(Date, parsed.Date);
    }

    [Theory]
    [InlineData("Merge pull request #5 from x/y")]
    [InlineData("Merge branch 'main' into feature")]
    [InlineData("update readme")]
    [InlineData("")]
    [InlineData("feat:missing space")]
    [InlineData("feat(): empty scope")]
    public void TryParse_NonConventionalMessage_ReturnsFalseWithNullResult(string message)
    {
        var ok = new ConventionalCommitParser().TryParse(Commit(message), out var result);

        Assert.False(ok);
        Assert.Null(result);
    }

    [Fact]
    public void TryParse_FooterLikeLineInMiddleOfBody_StaysInBody()
    {
        var parsed = Parse("fix: handle nulls\n\nNote: this only affects v2 clients.\n\nThe old path is kept for v1.");

        Assert.Equal("Note: this only affects v2 clients.\n\nThe old path is kept for v1.", parsed.Body);
        Assert.Empty(parsed.Footers);
    }

    [Fact]
    public void TryParse_FooterLikeLineWithoutBlankLineBefore_StaysInBody()
    {
        var parsed = Parse("feat: x\n\nsome text\nRefs: 1");

        Assert.Contains("Refs: 1", parsed.Body);
        Assert.Empty(parsed.Footers);
    }

    [Fact]
    public void TryParse_TrailingFooterParagraph_StillParsed()
    {
        var parsed = Parse("feat: x\n\nbody\n\nRefs: #12\nReviewed-by: Z");

        Assert.Equal("body", parsed.Body);
        Assert.Equal(2, parsed.Footers.Count);
        Assert.Equal("#12", parsed.Footers["Refs"]);
        Assert.Equal("Z", parsed.Footers["Reviewed-by"]);
    }

    [Fact]
    public void TryParse_BreakingChangeWithoutBlankLine_StillFooter()
    {
        var parsed = Parse("feat: x\nBREAKING CHANGE: gone");

        Assert.True(parsed.IsBreaking);
        Assert.Equal("gone", parsed.Footers["BREAKING CHANGE"]);
    }

    private static RawCommit Commit(string message) =>
        new("abc123", message, "Jane Doe", Date);

    private static ConventionalCommit Parse(string message)
    {
        var ok = new ConventionalCommitParser().TryParse(Commit(message), out var result);
        Assert.True(ok);
        return result!;
    }
}
