using DotnetChangelogGen.Models;

namespace DotnetChangelogGen;

/// <summary>
/// <see cref="IPullRequestProvider"/> backed by a fixed map of commit SHAs to pull requests held in memory.
/// </summary>
/// <remarks>
/// Useful for tests and for consumers that already have pull request data from another system.
/// SHA keys are compared case-insensitively. A requested SHA that is not stored verbatim is matched as a prefix
/// of a stored SHA, so short SHAs work. Each returned entry is keyed by the SHA that was requested.
/// </remarks>
public sealed class InMemoryPullRequestProvider : IPullRequestProvider
{
    private readonly Dictionary<string, PullRequestInfo> _pullRequestsBySha;

    /// <summary>
    /// Creates a provider over <paramref name="pullRequestsBySha"/>.
    /// </summary>
    /// <param name="pullRequestsBySha">Pull requests keyed by full commit SHA. The map is copied.</param>
    public InMemoryPullRequestProvider(IReadOnlyDictionary<string, PullRequestInfo> pullRequestsBySha)
    {
        ArgumentNullException.ThrowIfNull(pullRequestsBySha);

        _pullRequestsBySha = new Dictionary<string, PullRequestInfo>(pullRequestsBySha, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Stores <paramref name="pullRequest"/> under <paramref name="sha"/>, replacing any existing entry for that SHA.
    /// </summary>
    /// <param name="sha">Full commit SHA.</param>
    /// <param name="pullRequest">Pull request that introduced the commit.</param>
    /// <returns>This provider, so calls can be chained.</returns>
    public InMemoryPullRequestProvider Add(string sha, PullRequestInfo pullRequest)
    {
        ArgumentNullException.ThrowIfNull(sha);
        ArgumentNullException.ThrowIfNull(pullRequest);

        _pullRequestsBySha[sha] = pullRequest;
        return this;
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">
    /// A requested short SHA is a prefix of more than one stored SHA.
    /// </exception>
    public Task<IReadOnlyDictionary<string, PullRequestInfo>> GetPullRequestsAsync(
        IReadOnlyCollection<string> commitShas,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(commitShas);

        cancellationToken.ThrowIfCancellationRequested();

        var result = new Dictionary<string, PullRequestInfo>(StringComparer.OrdinalIgnoreCase);

        foreach (var sha in commitShas)
        {
            if (string.IsNullOrEmpty(sha))
            {
                continue;
            }

            if (_pullRequestsBySha.TryGetValue(sha, out var exact))
            {
                result[sha] = exact;
                continue;
            }

            var matches = _pullRequestsBySha
                .Where(entry => entry.Key.StartsWith(sha, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (matches.Count == 1)
            {
                result[sha] = matches[0].Value;
            }
            else if (matches.Count > 1)
            {
                throw new InvalidOperationException(
                    $"Ambiguous short SHA '{sha}' matches {matches.Count} commits: {string.Join(", ", matches.Select(entry => entry.Key))}.");
            }
        }

        return Task.FromResult<IReadOnlyDictionary<string, PullRequestInfo>>(result);
    }
}
