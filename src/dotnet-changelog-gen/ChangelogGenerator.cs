using System.Globalization;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen;

/// <summary>
/// Default <see cref="IChangelogGenerator"/>: reads commits, parses them, enriches with pull request data
/// and renders the result.
/// </summary>
public sealed class ChangelogGenerator : IChangelogGenerator
{
    private readonly ICommitSource _commitSource;
    private readonly IConventionalCommitParser _parser;
    private readonly IChangelogRenderer _renderer;
    private readonly IPullRequestProvider? _pullRequestProvider;

    /// <summary>
    /// Creates a generator from its pipeline components.
    /// </summary>
    /// <param name="commitSource">Source of raw commits.</param>
    /// <param name="parser">Conventional commit parser.</param>
    /// <param name="renderer">Output renderer.</param>
    /// <param name="pullRequestProvider">Optional pull request resolver; <see langword="null"/> disables PR enrichment.</param>
    /// <exception cref="ArgumentNullException">A required component is <see langword="null"/>.</exception>
    public ChangelogGenerator(
        ICommitSource commitSource,
        IConventionalCommitParser parser,
        IChangelogRenderer renderer,
        IPullRequestProvider? pullRequestProvider = null)
    {
        _commitSource = commitSource ?? throw new ArgumentNullException(nameof(commitSource));
        _parser = parser ?? throw new ArgumentNullException(nameof(parser));
        _renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
        _pullRequestProvider = pullRequestProvider;
    }

    /// <inheritdoc />
    public async Task<ChangelogRelease> BuildAsync(ChangelogOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ChangelogOptionsValidator.ThrowIfInvalid(options);

        IReadOnlyList<RawCommit> rawCommits = await _commitSource.GetCommitsAsync(
            options.RepositoryPath, options.FromRef, options.ToRef, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        List<ConventionalCommit> commits = ParseCommits(rawCommits, options);
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyDictionary<string, PullRequestInfo> pullRequests = new Dictionary<string, PullRequestInfo>();
        if (_pullRequestProvider is not null && commits.Count > 0)
        {
            pullRequests = await _pullRequestProvider.GetPullRequestsAsync(
                commits.Select(c => c.Sha).ToList(), cancellationToken);
        }
        cancellationToken.ThrowIfCancellationRequested();

        List<ChangelogEntry> entries = commits
            .Select(c =>
            {
                PullRequestInfo? pullRequest = pullRequests.GetValueOrDefault(c.Sha);
                ConventionalCommit commit = options.IncludePullRequestLinks
                    ? StripPullRequestSuffix(c, pullRequest)
                    : c;
                return new ChangelogEntry(commit, pullRequest);
            })
            .ToList();

        var sections = ChangelogSectionGrouper.Group(entries, options);
        string version = options.Version ?? VersionBumpInferrer.InferNextVersion(options.FromRef, entries);

        DateOnly? date = options.ReleaseDate;
        if (date is null && options.Version is not null)
        {
            date = DateOnly.FromDateTime(DateTime.UtcNow);
        }

        if (version == "Unreleased")
        {
            date = null;
        }

        bool hasBreakingChanges = entries.Any(e => e.Commit.IsBreaking);

        return new ChangelogRelease(version, date, sections, hasBreakingChanges);
    }

    /// <summary>
    /// Removes a trailing <c>(#N)</c> from the description when <paramref name="pullRequest"/> is <c>N</c>.
    /// Squash and merge-queue commits append the PR number to the subject; the renderer adds it back as a link.
    /// </summary>
    /// <returns>The commit with the suffix removed, or the original commit when nothing matches or stripping would leave an empty description.</returns>
    private static ConventionalCommit StripPullRequestSuffix(ConventionalCommit commit, PullRequestInfo? pullRequest)
    {
        if (pullRequest is null)
        {
            return commit;
        }

        string suffix = "(#" + pullRequest.Number.ToString(CultureInfo.InvariantCulture) + ")";
        if (!commit.Description.EndsWith(suffix, StringComparison.Ordinal))
        {
            return commit;
        }

        string description = commit.Description[..^suffix.Length].TrimEnd();
        return description.Length == 0 ? commit : commit with { Description = description };
    }

    private List<ConventionalCommit> ParseCommits(IReadOnlyList<RawCommit> rawCommits, ChangelogOptions options)
    {
        var commits = new List<ConventionalCommit>(rawCommits.Count);
        foreach (RawCommit raw in rawCommits)
        {
            if (_parser.TryParse(raw, out ConventionalCommit? commit) && commit is not null)
            {
                commits.Add(commit);
            }
            else if (!options.IgnoreNonConventionalCommits)
            {
                string shortSha = raw.Sha[..Math.Min(7, raw.Sha.Length)];
                string firstLine = raw.Message.Split('\n', 2)[0].TrimEnd('\r');
                throw new FormatException($"Commit {shortSha} is not a conventional commit: {firstLine}");
            }
        }

        return commits;
    }

    /// <inheritdoc />
    public async Task<string> GenerateAsync(ChangelogOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        ChangelogRelease release = await BuildAsync(options, cancellationToken).ConfigureAwait(false);
        return _renderer.Render(release, options);
    }
}
