using System.Text.RegularExpressions;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen;

/// <summary>
/// Default <see cref="IConventionalCommitParser"/>. Currently parses the header line only
/// (<c>&lt;type&gt;[(&lt;scope&gt;)][!]: &lt;description&gt;</c>); body and footers are not yet read.
/// </summary>
public sealed partial class ConventionalCommitParser : IConventionalCommitParser
{
    private const string MergePrefix = "Merge ";

    /// <inheritdoc />
    public bool TryParse(RawCommit commit, out ConventionalCommit? result)
    {
        ArgumentNullException.ThrowIfNull(commit);

        result = null;

        if (string.IsNullOrWhiteSpace(commit.Message))
        {
            return false;
        }

        var header = commit.Message.Split('\n', 2)[0].TrimEnd('\r');
        if (header.StartsWith(MergePrefix, StringComparison.Ordinal))
        {
            return false;
        }

        var match = HeaderRegex().Match(header);
        if (!match.Success)
        {
            return false;
        }

        result = new ConventionalCommit(
            Sha: commit.Sha,
            Type: match.Groups["type"].Value.ToLowerInvariant(),
            Scope: match.Groups["scope"].Success ? match.Groups["scope"].Value : null,
            Description: match.Groups["description"].Value,
            Body: null,
            IsBreaking: match.Groups["breaking"].Success,
            Footers: new Dictionary<string, string>(),
            Author: commit.Author,
            Date: commit.Date);

        return true;
    }

    [GeneratedRegex(
        @"^(?<type>[a-zA-Z]+)(?:\((?<scope>[^\s()]+)\))?(?<breaking>!)?: (?<description>\S.*?)\s*$",
        RegexOptions.CultureInvariant)]
    private static partial Regex HeaderRegex();
}
