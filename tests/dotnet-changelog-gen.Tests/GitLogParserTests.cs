using DotnetChangelogGen;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen.Tests;

public sealed class GitLogParserTests
{
    private const string Rs = GitLogParser.RecordSeparator;
    private const string Us = GitLogParser.FieldSeparator;

    [Fact]
    public void Parse_SingleRecord_ReturnsCommitWithAllFields()
    {
        const string sha = "3f2a9c1d0e4b5a6978655443322110ffeeddccbb";
        const string date = "2026-09-24T10:15:30+02:00";
        var output = $"{sha}{Us}Olena Kovalenko{Us}{date}{Us}feat: add export{Rs}\n";

        IReadOnlyList<RawCommit> commits = GitLogParser.Parse(output);

        var commit = Assert.Single(commits);
        Assert.Equal(sha, commit.Sha);
        Assert.Equal("Olena Kovalenko", commit.Author);
        Assert.Equal("feat: add export", commit.Message);
        Assert.Equal(new DateTimeOffset(2026, 9, 24, 10, 15, 30, TimeSpan.FromHours(2)), commit.Date);
        Assert.Equal(TimeSpan.FromHours(2), commit.Date.Offset);
    }

    [Fact]
    public void Parse_TwoRecords_PreservesOrder()
    {
        var output =
            $"aaaa1111{Us}Alice{Us}2026-09-24T10:15:30+00:00{Us}fix: first{Rs}\n" +
            $"bbbb2222{Us}Bob{Us}2026-09-23T09:00:00+00:00{Us}feat: second{Rs}\n";

        IReadOnlyList<RawCommit> commits = GitLogParser.Parse(output);

        Assert.Collection(
            commits,
            first =>
            {
                Assert.Equal("aaaa1111", first.Sha);
                Assert.Equal("fix: first", first.Message);
            },
            second =>
            {
                Assert.Equal("bbbb2222", second.Sha);
                Assert.Equal("feat: second", second.Message);
            });
    }

    [Fact]
    public void Parse_MultiLineMessage_KeepsInternalNewlinesAndTrimsTrailingNewlines()
    {
        const string message =
            "feat(parser): support footers\n" +
            "\n" +
            "Longer body line one.\n" +
            "Line two.\n" +
            "\n" +
            "BREAKING CHANGE: the old flag is gone\n" +
            "Refs: #12";
        var output = $"cccc3333{Us}Carol{Us}2026-09-24T10:15:30+00:00{Us}{message}\n\n\n{Rs}\n";

        var commit = Assert.Single(GitLogParser.Parse(output));

        Assert.Equal(message, commit.Message);
    }

    [Fact]
    public void Parse_TrailingSeparatorAndWhitespace_DoesNotAddEmptyCommit()
    {
        var output = $"dddd4444{Us}Dan{Us}2026-09-24T10:15:30+00:00{Us}fix: crash{Rs}\n\n   \r\n";

        var commits = GitLogParser.Parse(output);

        var commit = Assert.Single(commits);
        Assert.Equal("dddd4444", commit.Sha);
    }

    [Fact]
    public void Parse_EmptyString_ReturnsEmptyList()
    {
        Assert.Empty(GitLogParser.Parse(string.Empty));
    }

    [Fact]
    public void Parse_RecordWithThreeFields_ThrowsFormatExceptionWithRecordIndex()
    {
        var output =
            $"aaaa1111{Us}Alice{Us}2026-09-24T10:15:30+00:00{Us}fix: ok{Rs}\n" +
            $"bbbb2222{Us}Bob{Us}2026-09-24T10:15:30+00:00{Rs}\n";

        var exception = Assert.Throws<FormatException>(() => GitLogParser.Parse(output));

        Assert.Contains("Record 1", exception.Message);
        Assert.Contains("3 fields", exception.Message);
    }

    [Fact]
    public void Parse_UnicodeAuthorWithSpaces_PreservesName()
    {
        const string author = "Ірина Коваленко-Петрова 李 小龙";
        var output = $"eeee5555{Us}{author}{Us}2026-09-24T10:15:30+00:00{Us}docs: translate readme{Rs}\n";

        var commit = Assert.Single(GitLogParser.Parse(output));

        Assert.Equal(author, commit.Author);
    }

    [Fact]
    public void Format_ContainsPlaceholdersInOrder()
    {
        string format = GitLogParser.Format;

        int sha = format.IndexOf("%H", StringComparison.Ordinal);
        int author = format.IndexOf("%an", StringComparison.Ordinal);
        int date = format.IndexOf("%aI", StringComparison.Ordinal);
        int message = format.IndexOf("%B", StringComparison.Ordinal);

        Assert.True(sha >= 0 && author > sha && date > author && message > date,
            $"Placeholders out of order or missing in format: {format}");
    }
}
