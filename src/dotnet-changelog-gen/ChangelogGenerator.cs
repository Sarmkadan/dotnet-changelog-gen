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
    public Task<ChangelogRelease> BuildAsync(ChangelogOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        throw new NotImplementedException();
    }

    /// <inheritdoc />
    public Task<string> GenerateAsync(ChangelogOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        throw new NotImplementedException();
    }
}
