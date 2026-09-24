using DotnetChangelogGen.Models;

namespace DotnetChangelogGen;

/// <summary>
/// Entry point of the library: produces a changelog for a range of repository history.
/// </summary>
public interface IChangelogGenerator
{
    /// <summary>
    /// Builds the release model without rendering it. Useful for custom output formats or version inference.
    /// </summary>
    /// <param name="options">Generation options.</param>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    /// <returns>The structured release.</returns>
    Task<ChangelogRelease> BuildAsync(ChangelogOptions options, CancellationToken cancellationToken = default);

    /// <summary>
    /// Builds and renders the changelog in one call.
    /// </summary>
    /// <param name="options">Generation options.</param>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    /// <returns>The rendered changelog text.</returns>
    Task<string> GenerateAsync(ChangelogOptions options, CancellationToken cancellationToken = default);
}
