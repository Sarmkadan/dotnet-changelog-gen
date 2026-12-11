using System.Text;

namespace DotnetChangelogGen;

/// <summary>
/// Inserts a freshly rendered release block into an existing <c>CHANGELOG.md</c>, newest release first.
/// </summary>
public static class ChangelogFileUpdater
{
    private const string Title = "# Changelog";
    private const string UnreleasedVersion = "Unreleased";
    private const string LineSeparator = "\n";
    private const string CarriageReturnLineFeed = "\r\n";

    /// <summary>
    /// Inserts a rendered release directly above the first release heading. When the changelog already has a
    /// section for the same version as the rendered release, that section is replaced instead.
    /// </summary>
    /// <param name="existingContent">The current changelog text; may be empty or whitespace.</param>
    /// <param name="renderedRelease">The release block to insert, as produced by <see cref="IChangelogRenderer"/>.</param>
    /// <returns>The updated changelog text with <c>\n</c> line endings.</returns>
    public static string Insert(string existingContent, string renderedRelease)
    {
        ArgumentNullException.ThrowIfNull(existingContent);
        ArgumentException.ThrowIfNullOrWhiteSpace(renderedRelease);

        var release = Normalize(renderedRelease).TrimEnd('\n') + LineSeparator;
        var existing = Normalize(existingContent);

        if (string.IsNullOrWhiteSpace(existing))
        {
            return Title + LineSeparator + LineSeparator + release;
        }

        var lines = existing.Split('\n');
        var version = ReleaseVersion(release.Split('\n', 2)[0]);

        int start;
        int end;
        int sameVersion = version is null
            ? -1
            : Array.FindIndex(lines, line => IsSameVersion(ReleaseVersion(line), version));
        if (sameVersion >= 0)
        {
            start = sameVersion;
            end = FindNextReleaseLine(lines, start + 1);
        }
        else if (IsUnreleased(version))
        {
            start = FindNextReleaseLine(lines, 0);
            end = start;
        }
        else
        {
            int first = FindNextReleaseLine(lines, 0);
            if (first < lines.Length && IsUnreleased(ReleaseVersion(lines[first])))
            {
                start = FindNextReleaseLine(lines, first + 1);
                end = start;
            }
            else
            {
                start = first;
                end = first;
            }
        }

        var beforeEnd = start;
        while (beforeEnd > 0 && string.IsNullOrWhiteSpace(lines[beforeEnd - 1]))
        {
            beforeEnd--;
        }

        var afterStart = end;
        while (afterStart < lines.Length && string.IsNullOrWhiteSpace(lines[afterStart]))
        {
            afterStart++;
        }

        var builder = new StringBuilder();

        if (beforeEnd > 0)
        {
            builder.Append(string.Join(LineSeparator, lines, 0, beforeEnd)).Append(LineSeparator).Append(LineSeparator);
        }

        builder.Append(release);

        if (afterStart < lines.Length)
        {
            builder.Append(LineSeparator).Append(string.Join(LineSeparator, lines, afterStart, lines.Length - afterStart));
        }

        return builder.ToString();
    }

    /// <summary>
    /// Reads the changelog at <paramref name="path"/> (treating a missing file as empty), inserts the rendered
    /// release with <see cref="Insert"/> and writes the result back as UTF-8 without a byte order mark.
    /// </summary>
    /// <param name="path">The path of the changelog file to update.</param>
    /// <param name="renderedRelease">The release block to insert.</param>
    /// <param name="ct">A token used to cancel the file operations.</param>
    /// <returns>A task that completes when the file has been written.</returns>
    public static async Task UpdateFileAsync(string path, string renderedRelease, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var existing = File.Exists(path)
            ? await File.ReadAllTextAsync(path, ct).ConfigureAwait(false)
            : string.Empty;

        var updated = Insert(existing, renderedRelease);

        await File.WriteAllTextAsync(path, updated, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), ct)
            .ConfigureAwait(false);
    }

    private static string Normalize(string text) => text.Replace(CarriageReturnLineFeed, LineSeparator, StringComparison.Ordinal);

    /// <summary>
    /// Extracts the version from a heading such as <c>## [1.3.0] - 2026-09-24</c>; returns <see langword="null"/>
    /// for any other line.
    /// </summary>
    private static string? ReleaseVersion(string line)
    {
        if (!line.StartsWith("## [", StringComparison.Ordinal))
        {
            return null;
        }

        int close = line.IndexOf(']', 4);
        return close < 0 ? null : line[4..close];
    }

    private static bool IsUnreleased(string? version) =>
        string.Equals(version, UnreleasedVersion, StringComparison.OrdinalIgnoreCase);

    private static bool IsSameVersion(string? candidate, string version)
    {
        if (candidate is null)
        {
            return false;
        }

        return IsUnreleased(version)
            ? IsUnreleased(candidate)
            : string.Equals(candidate, version, StringComparison.Ordinal);
    }

    private static int FindNextReleaseLine(string[] lines, int from)
    {
        for (int i = from; i < lines.Length; i++)
        {
            if (ReleaseVersion(lines[i]) is not null)
            {
                return i;
            }
        }

        return lines.Length;
    }
}
