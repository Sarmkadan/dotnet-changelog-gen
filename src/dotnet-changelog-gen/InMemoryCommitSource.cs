using DotnetChangelogGen.Models;

namespace DotnetChangelogGen;

/// <summary>
/// <see cref="ICommitSource"/> backed by a fixed set of commits held in memory.
/// </summary>
/// <remarks>
/// Useful for tests and for consumers that already have commits from another system, such as a hosting API.
/// Commits are sorted newest-first by <see cref="RawCommit.Date"/>. Refs are matched as SHA prefixes,
/// so short SHAs work. The <c>repositoryPath</c> argument is ignored.
/// </remarks>
public sealed class InMemoryCommitSource : ICommitSource
{
    private readonly List<RawCommit> _commits;

    /// <summary>
    /// Creates a commit source over <paramref name="commits"/>.
    /// </summary>
    /// <param name="commits">Commits to serve. They are sorted newest-first; equal dates keep their input order.</param>
    public InMemoryCommitSource(IEnumerable<RawCommit> commits)
    {
        ArgumentNullException.ThrowIfNull(commits);

        _commits = commits.OrderByDescending(commit => commit.Date).ToList();
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentException">
    /// <paramref name="fromRef"/> does not match any commit SHA.
    /// </exception>
    public Task<IReadOnlyList<RawCommit>> GetCommitsAsync(
        string repositoryPath,
        string? fromRef,
        string toRef,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(toRef);

        cancellationToken.ThrowIfCancellationRequested();

        if (fromRef is null)
        {
            return Task.FromResult<IReadOnlyList<RawCommit>>(_commits.ToList());
        }

        var fromIndex = IndexOfSha(fromRef);
        if (fromIndex < 0)
        {
            throw new ArgumentException($"No commit matches '{fromRef}'.", nameof(fromRef));
        }

        // Newest-first: commits newer than fromRef sit before its index.
        // A toRef that is not found (including "HEAD") means "all newer commits", i.e. start at the newest.
        var toIndex = IndexOfSha(toRef);
        var start = toIndex < 0 ? 0 : toIndex;

        var result = start < fromIndex
            ? _commits.GetRange(start, fromIndex - start)
            : [];

        return Task.FromResult<IReadOnlyList<RawCommit>>(result);
    }

    private int IndexOfSha(string sha)
    {
        return _commits.FindIndex(commit => commit.Sha.StartsWith(sha, StringComparison.Ordinal));
    }
}
