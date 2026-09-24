using DotnetChangelogGen.Models;

namespace DotnetChangelogGen;

/// <summary>
/// Supplies raw commits for a range of a repository's history.
/// </summary>
/// <remarks>
/// Implementations may wrap the <c>git</c> CLI, libgit2, or a hosting provider API.
/// Commits are expected in reverse chronological order (newest first).
/// </remarks>
public interface ICommitSource
{
    /// <summary>
    /// Reads commits reachable from <paramref name="toRef"/> but not from <paramref name="fromRef"/>.
    /// </summary>
    /// <param name="repositoryPath">Local path of the repository.</param>
    /// <param name="fromRef">Exclusive lower bound (tag, branch or SHA); <see langword="null"/> means the root commit.</param>
    /// <param name="toRef">Inclusive upper bound (tag, branch or SHA), typically <c>HEAD</c>.</param>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    /// <returns>Raw commits in the range.</returns>
    Task<IReadOnlyList<RawCommit>> GetCommitsAsync(
        string repositoryPath,
        string? fromRef,
        string toRef,
        CancellationToken cancellationToken = default);
}
