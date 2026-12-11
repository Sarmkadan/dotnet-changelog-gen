using System.Text;
using DotnetChangelogGen;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen.Tests;

public sealed class GitLogParserTests
{
    private const string Rs = GitLogParser.RecordSeparator;
    private const string Us = GitLogParser.FieldSeparator;

    private static readonly string[] Authors =
    {
        "Olena Kovalenko",
        "Ірина Коваленко-Петрова",
        "李 小龙",
        "Jean-Luc Picard",
        "Zoë Ångström",
    };

    private static readonly string[] MessageFragments =
    {
        "feat: add export",
        "fix(parser): trim",
        "BREAKING CHANGE: old flag gone",
        "\"quoted\" text",
        "emoji 🚀",
        "Refs: #12",
        "pasted\u001fterminal",
        "tab\tinside",
        "ünïcode",
    };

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
    public void Parse_MessageContainingFieldSeparator_KeepsItInMessage()
    {
        var output = $"abc1234{Us}Ann{Us}2026-01-02T03:04:05+00:00{Us}feat: a{Us}b{Rs}\n";

        var commit = Assert.Single(GitLogParser.Parse(output));

        Assert.Equal("feat: a" + Us + "b", commit.Message);
    }

    [Fact]
    public void Parse_RecordWithTwoFields_ErrorNamesShaPrefix()
    {
        var output = $"deadbeefcafe0000{Us}Ann{Rs}\n";

        var exception = Assert.Throws<FormatException>(() => GitLogParser.Parse(output));

        Assert.Contains("deadbeefcafe", exception.Message);
        Assert.Contains("2 fields", exception.Message);
    }

    [Fact]
    public void Parse_EmptySha_ThrowsFormatException()
    {
        var output = $"{Us}Ann{Us}2026-01-02T03:04:05+00:00{Us}msg{Rs}\n";

        var exception = Assert.Throws<FormatException>(() => GitLogParser.Parse(output));

        Assert.Contains("Record 0", exception.Message);
        Assert.Contains("empty commit SHA", exception.Message);
    }

    [Fact]
    public void Parse_GeneratedCommits_RoundTrip()
    {
        var random = new Random(7);
        var expected = new List<(string Sha, string Author, DateTimeOffset Date, string Message)>();
        var output = new StringBuilder();

        for (var i = 0; i < 500; i++)
        {
            var sha = RandomSha(random);
            var author = Authors[random.Next(Authors.Length)];
            var date = RandomDate(random);
            var message = RandomMessage(random);

            expected.Add((sha, author, date, message));
            output.Append(sha).Append(Us).Append(author).Append(Us)
                .Append(date.ToString("yyyy-MM-ddTHH:mm:sszzz")).Append(Us)
                .Append(message).Append('\n').Append(Rs).Append('\n');
        }

        IReadOnlyList<RawCommit> actual = GitLogParser.Parse(output.ToString());

        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected[i].Sha, actual[i].Sha);
            Assert.Equal(expected[i].Author, actual[i].Author);
            Assert.Equal(expected[i].Date, actual[i].Date);
            Assert.Equal(expected[i].Date.Offset, actual[i].Date.Offset);
            Assert.Equal(expected[i].Message, actual[i].Message);
        }
    }

    private static string RandomSha(Random random)
    {
        const string hex = "0123456789abcdef";
        var chars = new char[40];
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = hex[random.Next(hex.Length)];
        }

        return new string(chars);
    }

    private static DateTimeOffset RandomDate(Random random)
    {
        var offset = TimeSpan.FromMinutes(random.Next(-12 * 60, 14 * 60 + 1));
        var utc = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
        return utc.AddSeconds(random.Next(0, 800_000_000)).ToOffset(offset);
    }

    private static string RandomMessage(Random random)
    {
        var lines = new string[random.Next(1, 6)];
        for (var i = 0; i < lines.Length; i++)
        {
            var parts = new string[random.Next(1, 4)];
            for (var j = 0; j < parts.Length; j++)
            {
                parts[j] = MessageFragments[random.Next(MessageFragments.Length)];
            }

            lines[i] = string.Join(' ', parts);
        }

        return string.Join('\n', lines);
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
