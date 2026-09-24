using DotnetChangelogGen.Models;

namespace DotnetChangelogGen;

/// <summary>
/// Renders a <see cref="ChangelogRelease"/> model into its final textual form.
/// </summary>
public interface IChangelogRenderer
{
    /// <summary>
    /// Renders a single release section.
    /// </summary>
    /// <param name="release">The release to render.</param>
    /// <param name="options">Options controlling links, headings and formatting.</param>
    /// <returns>The rendered text (Markdown by default).</returns>
    string Render(ChangelogRelease release, ChangelogOptions options);
}
