using System.Text;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen.Tests;

public sealed class ConventionalCommitParserFuzzTests
{
    private const int Seed = 20260101;
    private const int GarbageCount = 3000;
    private const int ValidCount = 1000;
    private const string Sha = "abcdef1234567";
    private const string Letters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string Alnum = Letters + "0123456789";

    private static readonly DateTimeOffset Date = DateTimeOffset.UnixEpoch;
    private static readonly string[] GarbageAlphabet = BuildGarbageAlphabet();

    [Fact]
    public void TryParse_ArbitraryInput_NeverThrowsAndResultMatchesReturnValue()
    {
        foreach (var message in GarbageMessages())
        {
            var returned = ParseOrFail(message, out var result);

            Assert.True((result is null) == !returned, Describe(message));
        }
    }

    [Fact]
    public void TryParse_ArbitraryInput_SuccessImpliesWellFormedCommit()
    {
        foreach (var message in GarbageMessages())
        {
            if (!ParseOrFail(message, out var result))
            {
                continue;
            }

            var commit = result!;

            Assert.True(
                commit.Type.Length > 0 && commit.Type.All(ch => ch is >= 'a' and <= 'z'),
                $"Type is not non-empty ASCII lowercase. {Describe(message)}");
            Assert.True(
                commit.Description.Length > 0 && commit.Description == commit.Description.Trim(),
                $"Description is empty or not trimmed. {Describe(message)}");
            Assert.True(
                commit.Scope is null || !commit.Scope.Any(ch => char.IsWhiteSpace(ch) || ch is '(' or ')'),
                $"Scope contains whitespace or parentheses. {Describe(message)}");
            Assert.True(
                commit.Body is null || (commit.Body.Length > 0 && !commit.Body.Contains('\r')),
                $"Body is empty or contains '\\r'. {Describe(message)}");
            Assert.True(commit.Sha == Sha, Describe(message));
        }
    }

    [Fact]
    public void TryParse_GeneratedValidMessages_RoundTripHeaderParts()
    {
        var rng = new Random(Seed);

        for (var i = 0; i < ValidCount; i++)
        {
            var (message, expected) = ValidMessage(rng);

            Assert.True(ParseOrFail(message, out var result), Describe(message));

            var commit = result!;
            Assert.True(commit.Type == expected.Type, $"Type '{commit.Type}' != '{expected.Type}'. {Describe(message)}");
            Assert.True(commit.Scope == expected.Scope, $"Scope '{commit.Scope}' != '{expected.Scope}'. {Describe(message)}");
            Assert.True(
                commit.Description == expected.Description,
                $"Description '{commit.Description}' != '{expected.Description}'. {Describe(message)}");
            Assert.True(
                commit.IsBreaking == expected.IsBreaking,
                $"IsBreaking {commit.IsBreaking} != {expected.IsBreaking}. {Describe(message)}");
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\n")]
    [InlineData("\r\n\r\n")]
    [InlineData("\t")]
    public void TryParse_WhitespaceOnlyMessages_ReturnFalse(string message)
    {
        var returned = ParseOrFail(message, out var result);

        Assert.True(!returned, Describe(message));
        Assert.True(result is null, Describe(message));
    }

    [Theory]
    [InlineData("Merge branch 'x' into main")]
    [InlineData("Merge pull request #1 from a/b")]
    public void TryParse_HeaderStartingWithMerge_ReturnsFalse(string message)
    {
        var returned = ParseOrFail(message, out var result);

        Assert.True(!returned, Describe(message));
        Assert.True(result is null, Describe(message));
    }

    private static IEnumerable<string> GarbageMessages()
    {
        var rng = new Random(Seed);

        for (var i = 0; i < GarbageCount; i++)
        {
            var target = rng.Next(0, 201);
            var sb = new StringBuilder();
            while (sb.Length < target)
            {
                sb.Append(GarbageAlphabet[rng.Next(GarbageAlphabet.Length)]);
            }

            var text = sb.Length > target ? sb.ToString(0, target) : sb.ToString();

            // Truncation must not leave a lone high surrogate, which Uri.EscapeDataString cannot report.
            if (text.Length > 0 && char.IsHighSurrogate(text[^1]))
            {
                text = text[..^1];
            }

            yield return text;
        }
    }

    private static string[] BuildGarbageAlphabet()
    {
        var alphabet = new List<string>();

        foreach (var ch in Alnum + " \n\r\t:()!#-\u001e\u001f")
        {
            alphabet.Add(ch.ToString());
        }

        alphabet.Add("\u0301");
        alphabet.Add("\uD83D\uDE00");
        alphabet.Add("BREAKING CHANGE: ");
        alphabet.Add("feat");
        alphabet.Add("fix(");

        return alphabet.ToArray();
    }

    private sealed record Expected(string Type, string? Scope, string Description, bool IsBreaking);

    private static (string Message, Expected Expected) ValidMessage(Random rng)
    {
        var type = RandomText(rng, Letters, 1, 8);
        var scope = rng.Next(2) == 0 ? null : RandomText(rng, Alnum + "-/", 1, 10);
        var bang = rng.Next(2) == 0;
        var description = RandomDescription(rng);
        var sep = rng.Next(2) == 0 ? "\n" : "\r\n";

        var paragraphs = new List<string>
        {
            type + (scope is null ? string.Empty : $"({scope})") + (bang ? "!" : string.Empty) + ": " + description,
        };

        if (rng.Next(2) == 0)
        {
            var bodyParagraphs = rng.Next(1, 4);
            for (var p = 0; p < bodyParagraphs; p++)
            {
                var lines = new string[rng.Next(1, 3)];
                for (var l = 0; l < lines.Length; l++)
                {
                    lines[l] = RandomWords(rng);
                }

                paragraphs.Add(string.Join(sep, lines));
            }
        }

        var breakingFooter = false;
        if (rng.Next(2) == 0)
        {
            var footers = rng.Next(1, 3);
            for (var f = 0; f < footers; f++)
            {
                if (rng.Next(2) == 0)
                {
                    paragraphs.Add($"Refs: {rng.Next(1, 10000)}");
                }
                else
                {
                    paragraphs.Add("BREAKING CHANGE: " + RandomWords(rng));
                    breakingFooter = true;
                }
            }
        }

        var message = string.Join(sep + sep, paragraphs);
        return (message, new Expected(type.ToLowerInvariant(), scope, description, bang || breakingFooter));
    }

    private static string RandomText(Random rng, string alphabet, int minLength, int maxLength)
    {
        var chars = new char[rng.Next(minLength, maxLength + 1)];
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = alphabet[rng.Next(alphabet.Length)];
        }

        return new string(chars);
    }

    // Printable ASCII only; the first and last characters are never whitespace so the parsed description equals it.
    private static string RandomDescription(Random rng)
    {
        var chars = new char[rng.Next(1, 61)];
        for (var i = 0; i < chars.Length; i++)
        {
            var ch = (char)rng.Next(0x20, 0x7F);
            chars[i] = (i == 0 || i == chars.Length - 1) && ch == ' ' ? 'x' : ch;
        }

        return new string(chars);
    }

    private static string RandomWords(Random rng)
    {
        var words = new string[rng.Next(1, 7)];
        for (var i = 0; i < words.Length; i++)
        {
            words[i] = RandomText(rng, Alnum, 1, 8);
        }

        return string.Join(' ', words);
    }

    private static bool ParseOrFail(string message, out ConventionalCommit? result)
    {
        try
        {
            return new ConventionalCommitParser().TryParse(new RawCommit(Sha, message, "Fuzz", Date), out result);
        }
        catch (Exception ex)
        {
            Assert.Fail($"TryParse threw {ex.GetType().FullName}: {ex.Message}. {Describe(message)}");
            result = null;
            return false;
        }
    }

    private static string Describe(string message) =>
        $"seed={Seed}, message=\"{Uri.EscapeDataString(message)}\"";
}
