using DotnetChangelogGen.Models;

namespace DotnetChangelogGen;

/// <summary>
/// Parses commit messages according to the Conventional Commits specification.
/// </summary>
public interface IConventionalCommitParser
{
    /// <summary>
    /// Attempts to parse a raw commit into a <see cref="ConventionalCommit"/>.
    /// </summary>
    /// <param name="commit">The raw commit to parse.</param>
    /// <param name="result">The parsed commit when successful; otherwise <see langword="null"/>.</param>
    /// <returns>
    /// <see langword="true"/> if the message conforms to the specification; <see langword="false"/> otherwise
    /// (e.g. merge commits or free-form messages).
    /// </returns>
    bool TryParse(RawCommit commit, out ConventionalCommit? result);
}
