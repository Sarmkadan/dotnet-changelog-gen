using DotnetChangelogGen.Models;

namespace DotnetChangelogGen;

/// <summary>
/// <see cref="IPullRequestProvider"/> backed by a fixed map of commit SHAs to pull requests held in memory.
/// </summary>
/// <remarks>
/// Useful for tests and for consumers that already have pull request data from another system.
/// SHA keys are compared case-insensitively. Keys may be full or abbreviated SHAs of at least 7 characters.
/// A requested SHA matches a stored key that equals it, or that it is a prefix of, or that is a prefix of it.
/// Keys shorter than 7 characters match only exactly. Each returned entry is keyed by the SHA that was requested.
/// </remarks>
public sealed class InMemoryPullRequestProvider : IPullRequestProvider
{
    private const int MinAbbreviatedShaLength = 7;

    private readonly Dictionary<string, PullRequestInfo> _pullRequestsBySha;

    /// <summary>
    /// Creates a provider over <paramref name="pullRequestsBySha"/>.
    /// </summary>
    /// <param name="pullRequestsBySha">
    /// Pull requests keyed by full or abbreviated (at least 7 characters) commit SHA. The map is copied.
    /// </param>
    public InMemoryPullRequestProvider(IReadOnlyDictionary<string, PullRequestInfo> pullRequestsBySha)
    {
        ArgumentNullException.ThrowIfNull(pullRequestsBySha);

        _pullRequestsBySha = new Dictionary<string, PullRequestInfo>(pullRequestsBySha, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Stores <paramref name="pullRequest"/> under <paramref name="sha"/>, replacing any existing entry for that SHA.
    /// </summary>
    /// <param name="sha">Full or abbreviated (at least 7 characters) commit SHA.</param>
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
    /// A requested SHA matches more than one stored key.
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

            var matches = FindAbbreviationMatches(sha);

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

    private List<KeyValuePair<string, PullRequestInfo>> FindAbbreviationMatches(string sha)
    {
        var matches = new List<KeyValuePair<string, PullRequestInfo>>();

        foreach (var entry in _pullRequestsBySha)
        {
            if (IsAbbreviationPair(sha, entry.Key))
            {
                matches.Add(entry);
            }
        }

        return matches;
    }

    private static bool IsAbbreviationPair(string sha, string storedSha)
    {
        var (shorter, longer) = sha.Length <= storedSha.Length ? (sha, storedSha) : (storedSha, sha);

        return shorter.Length >= MinAbbreviatedShaLength
            && longer.StartsWith(shorter, StringComparison.OrdinalIgnoreCase);
    }
}
