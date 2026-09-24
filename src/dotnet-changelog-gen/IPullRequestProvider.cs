using DotnetChangelogGen.Models;

namespace DotnetChangelogGen;

/// <summary>
/// Resolves the pull request that introduced a given commit.
/// </summary>
/// <remarks>
/// Optional in the pipeline. When no provider is configured, entries are rendered from commit data alone.
/// </remarks>
public interface IPullRequestProvider
{
    /// <summary>
    /// Looks up pull request metadata for a set of commits in one round trip where possible.
    /// </summary>
    /// <param name="commitShas">Commit SHAs to resolve.</param>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    /// <returns>
    /// A map from commit SHA to pull request info. SHAs with no associated pull request are omitted.
    /// </returns>
    Task<IReadOnlyDictionary<string, PullRequestInfo>> GetPullRequestsAsync(
        IReadOnlyCollection<string> commitShas,
        CancellationToken cancellationToken = default);
}
