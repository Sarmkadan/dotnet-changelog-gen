using System.Text;
using System.Text.RegularExpressions;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen;

/// <summary>
/// Default <see cref="IConventionalCommitParser"/>. Parses the header
/// (<c>&lt;type&gt;[(&lt;scope&gt;)][!]: &lt;description&gt;</c>), the optional body, and the optional footers.
/// </summary>
public sealed partial class ConventionalCommitParser : IConventionalCommitParser
{
    private const string MergePrefix = "Merge ";
    private const string BreakingChangeToken = "BREAKING CHANGE";

    /// <inheritdoc />
    public bool TryParse(RawCommit commit, out ConventionalCommit? result)
    {
        ArgumentNullException.ThrowIfNull(commit);

        result = null;

        if (string.IsNullOrWhiteSpace(commit.Message))
        {
            return false;
        }

        var lines = commit.Message.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var header = lines[0];
        if (header.StartsWith(MergePrefix, StringComparison.Ordinal))
        {
            return false;
        }

        var match = HeaderRegex().Match(header);
        if (!match.Success)
        {
            return false;
        }

        var (body, footers) = ParseBodyAndFooters(lines);

        result = new ConventionalCommit(
            Sha: commit.Sha,
            Type: match.Groups["type"].Value.ToLowerInvariant(),
            Scope: match.Groups["scope"].Success ? match.Groups["scope"].Value : null,
            Description: match.Groups["description"].Value,
            Body: body,
            IsBreaking: match.Groups["breaking"].Success || footers.ContainsKey(BreakingChangeToken),
            Footers: footers,
            Author: commit.Author,
            Date: commit.Date);

        return true;
    }

    /// <summary>
    /// Splits the lines following the header into a body and a footer dictionary. The footer block is found by
    /// <see cref="FindFooterStart"/> and runs to the end of the message; a footer value continues across lines
    /// until the next footer token.
    /// </summary>
    private static (string? Body, Dictionary<string, string> Footers) ParseBodyAndFooters(string[] lines)
    {
        var footers = new Dictionary<string, string>(StringComparer.Ordinal);

        var footerStart = FindFooterStart(lines);
        var bodyEnd = footerStart < 0 ? lines.Length : footerStart;

        var body = string.Join('\n', lines, 1, bodyEnd - 1).Trim();

        if (footerStart < 0)
        {
            return (body.Length == 0 ? null : body, footers);
        }

        string? token = null;
        var value = new StringBuilder();

        for (var i = footerStart; i < lines.Length; i++)
        {
            var footer = FooterRegex().Match(lines[i]);
            if (footer.Success)
            {
                if (token is not null)
                {
                    footers[token] = value.ToString().Trim();
                }

                token = NormalizeToken(footer.Groups["token"].Value);
                value.Clear().Append(footer.Groups["value"].Value);
            }
            else
            {
                value.Append('\n').Append(lines[i]);
            }
        }

        if (token is not null)
        {
            footers[token] = value.ToString().Trim();
        }

        return (body.Length == 0 ? null : body, footers);
    }

    /// <summary>
    /// Returns the index of the first footer line, or -1 when there is no footer block. The footer block is the
    /// trailing run of paragraphs that each start with a line matching <see cref="FooterRegex"/>; a paragraph
    /// starting with any other line ends the run and stays in the body. A line starting with
    /// <c>BREAKING CHANGE: </c> or <c>BREAKING-CHANGE: </c> always starts the block.
    /// </summary>
    private static int FindFooterStart(string[] lines)
    {
        var footerStart = -1;

        // lines[0] is the header and lines[1] cannot start a paragraph, so paragraph starts begin at index 2.
        for (var i = 2; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]) || !string.IsNullOrWhiteSpace(lines[i - 1]))
            {
                continue;
            }

            if (!FooterRegex().IsMatch(lines[i]))
            {
                footerStart = -1;
            }
            else if (footerStart < 0)
            {
                footerStart = i;
            }
        }

        var breakingStart = Array.FindIndex(lines, 1, IsBreakingChangeLine);
        if (breakingStart >= 0 && (footerStart < 0 || breakingStart < footerStart))
        {
            return breakingStart;
        }

        return footerStart;
    }

    private static bool IsBreakingChangeLine(string line) =>
        line.StartsWith("BREAKING CHANGE: ", StringComparison.Ordinal) ||
        line.StartsWith("BREAKING-CHANGE: ", StringComparison.Ordinal);

    private static string NormalizeToken(string token) =>
        token == "BREAKING-CHANGE" ? BreakingChangeToken : token;

    [GeneratedRegex(
        @"^(?<type>[a-zA-Z]+)(?:\((?<scope>[^\s()]+)\))?(?<breaking>!)?: (?<description>\S.*?)\s*$",
        RegexOptions.CultureInvariant)]
    private static partial Regex HeaderRegex();

    [GeneratedRegex(
        @"^(?<token>BREAKING[ -]CHANGE|\w+(?:-\w+)*)(?:: | #)(?<value>.*)$",
        RegexOptions.CultureInvariant)]
    private static partial Regex FooterRegex();
}
