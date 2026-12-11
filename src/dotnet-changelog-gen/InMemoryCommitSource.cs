using DotnetChangelogGen.Models;

namespace DotnetChangelogGen;

/// <summary>
/// <see cref="ICommitSource"/> backed by a fixed set of commits held in memory.
/// </summary>
/// <remarks>
/// Useful for tests and for consumers that already have commits from another system, such as a hosting API.
/// Commits are sorted newest-first by <see cref="RawCommit.Date"/>. A ref matches a commit whose SHA equals it
/// (case-insensitive), or else a commit whose SHA starts with it (case-insensitive), so short SHAs work.
/// A prefix that matches more than one commit is an error. A <c>toRef</c> that matches no commit, such as
/// <c>HEAD</c>, starts at the newest commit. The <c>repositoryPath</c> argument is ignored.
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
    /// <inheritdoc />
    /// <remarks>
    /// With <paramref name="fromRef"/> null, returns <paramref name="toRef"/> and every older commit.
    /// With both refs set, returns the commits from <paramref name="toRef"/> (inclusive) up to
    /// <paramref name="fromRef"/> (exclusive), or an empty list when <paramref name="toRef"/> is not newer than
    /// <paramref name="fromRef"/>.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// <paramref name="fromRef"/> does not match any commit, or <paramref name="fromRef"/> or <paramref name="toRef"/>
    /// is empty or whitespace.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="fromRef"/> or <paramref name="toRef"/> is a prefix of more than one commit SHA.
    /// </exception>
    public Task<IReadOnlyList<RawCommit>> GetCommitsAsync(
        string repositoryPath,
        string? fromRef,
        string toRef,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(toRef);
        ArgumentException.ThrowIfNullOrWhiteSpace(toRef, nameof(toRef));
        if (fromRef is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(fromRef, nameof(fromRef));
        }

        cancellationToken.ThrowIfCancellationRequested();

        // Newest-first: commits newer than fromRef sit before its index.
        // A toRef that is not found (including "HEAD") means "all newer commits", i.e. start at the newest.
        var toIndex = IndexOfRef(toRef);
        var start = toIndex < 0 ? 0 : toIndex;

        if (fromRef is null)
        {
            return Task.FromResult<IReadOnlyList<RawCommit>>(_commits.GetRange(start, _commits.Count - start));
        }

        var fromIndex = IndexOfRef(fromRef);
        if (fromIndex < 0)
        {
            throw new ArgumentException($"No commit matches '{fromRef}'.", nameof(fromRef));
        }

        var result = start < fromIndex
            ? _commits.GetRange(start, fromIndex - start)
            : [];

        return Task.FromResult<IReadOnlyList<RawCommit>>(result);
    }

    /// <summary>
    /// Returns the index of the commit that <paramref name="reference"/> names, or -1 when none does.
    /// An exact SHA match wins over prefix matches. A prefix that matches several commits is rejected.
    /// </summary>
    private int IndexOfRef(string reference)
    {
        var exact = _commits.FindIndex(commit => commit.Sha.Equals(reference, StringComparison.OrdinalIgnoreCase));
        if (exact >= 0)
        {
            return exact;
        }

        var matches = new List<int>();
        for (var i = 0; i < _commits.Count; i++)
        {
            if (_commits[i].Sha.StartsWith(reference, StringComparison.OrdinalIgnoreCase))
            {
                matches.Add(i);
            }
        }

        if (matches.Count > 1)
        {
            throw new InvalidOperationException($"Ambiguous short SHA '{reference}' matches {matches.Count} commits.");
        }

        return matches.Count == 1 ? matches[0] : -1;
    }
}
