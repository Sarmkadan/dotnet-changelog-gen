using System.Globalization;
using System.Text;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen;

/// <summary>
/// Default <see cref="IChangelogRenderer"/>: renders a release as Keep a Changelog Markdown.
/// </summary>
public sealed class MarkdownChangelogRenderer : IChangelogRenderer
{
    private const string LineSeparator = "\n";
    private const string DateFormat = "yyyy-MM-dd";
    private const int ShortShaLength = 7;

    /// <summary>
    /// Renders a release as a version heading followed by one <c>###</c> block per non-empty section.
    /// When <see cref="ChangelogOptions.IncludeCommitLinks"/> is <see langword="true"/> but
    /// <see cref="ChangelogOptions.RepositoryUrl"/> is <see langword="null"/>, the commit link is omitted.
    /// </summary>
    /// <param name="release">The release to render.</param>
    /// <param name="options">Options controlling links, headings and formatting.</param>
    /// <returns>The Markdown text, terminated by a single newline.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="release"/> or <paramref name="options"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="release"/> has a <see langword="null"/> or whitespace <see cref="ChangelogRelease.Version"/>, or a <see langword="null"/> <see cref="ChangelogRelease.Sections"/>.</exception>
    public string Render(ChangelogRelease release, ChangelogOptions options)
    {
        ArgumentNullException.ThrowIfNull(release);
        ArgumentNullException.ThrowIfNull(options);

        if (string.IsNullOrWhiteSpace(release.Version))
        {
            throw new ArgumentException("Release version must not be null or whitespace.", nameof(release));
        }

        if (release.Sections is null)
        {
            throw new ArgumentException("Release sections must not be null.", nameof(release));
        }

        var builder = new StringBuilder();

        builder.Append("## [").Append(release.Version).Append(']');
        if (release.Date is { } date)
        {
            builder.Append(" - ").Append(date.ToString(DateFormat, CultureInfo.InvariantCulture));
        }

        builder.Append(LineSeparator);

        foreach (var (title, entries) in release.Sections)
        {
            if (entries.Count == 0)
            {
                continue;
            }

            builder.Append(LineSeparator);
            builder.Append("### ").Append(title).Append(LineSeparator);

            foreach (var entry in entries)
            {
                builder.Append("- ").Append(FormatEntry(entry, options)).Append(LineSeparator);
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// Formats a single changelog bullet (without the leading <c>- </c>).
    /// </summary>
    /// <param name="entry">The entry to format.</param>
    /// <param name="options">Options controlling links, headings and formatting.</param>
    /// <returns>The bullet text, e.g. <c>**api:** expose bulk export endpoint</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="entry"/> or <paramref name="options"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="entry"/>.<see cref="ChangelogEntry.Commit"/> is <see langword="null"/>.</exception>
    public string FormatEntry(ChangelogEntry entry, ChangelogOptions options)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(options);

        if (entry.Commit is null)
        {
            throw new ArgumentException("Changelog entry must have a commit.", nameof(entry));
        }

        var commit = entry.Commit;
        var pullRequest = entry.PullRequest;
        var builder = new StringBuilder();

        if (options.IncludeScope && commit.Scope is not null)
        {
            builder.Append("**").Append(MarkdownEscaper.EscapeInline(commit.Scope)).Append(":** ");
        }

        builder.Append(MarkdownEscaper.EscapeInline(commit.Description));

        var suffixes = new List<string>();

        if (options.IncludePullRequestLinks && pullRequest is not null)
        {
            suffixes.Add(pullRequest.Url is { } prUrl
                ? $"([#{pullRequest.Number}]({prUrl.OriginalString}))"
                : $"(#{pullRequest.Number})");
        }

        if (options.IncludeAuthors && pullRequest is not null)
        {
            suffixes.Add($"@{pullRequest.Author}");
        }

        if (options.IncludeCommitLinks && options.RepositoryUrl is { } repositoryUrl)
        {
            var baseUrl = repositoryUrl.OriginalString.TrimEnd('/');
            var shortSha = commit.Sha[..Math.Min(ShortShaLength, commit.Sha.Length)];
            suffixes.Add($"([{shortSha}]({baseUrl}/commit/{commit.Sha}))");
        }

        if (suffixes.Count > 0)
        {
            builder.Append(' ').Append(string.Join(' ', suffixes));
        }

        return builder.ToString();
    }
}
