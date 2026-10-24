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
    /// Splits the lines following the header into a body and a footer dictionary. Footers start at the first
    /// line that matches <see cref="FooterRegex"/> and run to the end of the message; a footer value continues
    /// across lines until the next footer token.
    /// </summary>
    private static (string? Body, Dictionary<string, string> Footers) ParseBodyAndFooters(string[] lines)
    {
        var footers = new Dictionary<string, string>(StringComparer.Ordinal);

        var footerStart = Array.FindIndex(lines, 1, line => FooterRegex().IsMatch(line));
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
