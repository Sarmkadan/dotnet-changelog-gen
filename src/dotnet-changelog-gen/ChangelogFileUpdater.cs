using System.Security.Cryptography;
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
    /// release with <see cref="Insert"/> and writes the result back as UTF-8 without a byte order mark. The parent
    /// directory is created when it does not exist. The new content is written to a temporary file next to the
    /// target and moved over it, so the replace is atomic on the same volume: a failure or cancellation leaves the
    /// previous file intact. A file whose content would not change is not rewritten.
    /// </summary>
    /// <param name="path">The path of the changelog file to update; a relative path is resolved against the current directory.</param>
    /// <param name="renderedRelease">The release block to insert; must not be null, empty or whitespace.</param>
    /// <param name="ct">A token used to cancel the file operations; a cancelled update leaves the file unchanged.</param>
    /// <returns>A task that completes when the file has been written or already holds the same content.</returns>
    public static async Task UpdateFileAsync(string path, string renderedRelease, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(renderedRelease);
        ct.ThrowIfCancellationRequested();

        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        bool exists = File.Exists(fullPath);
        var existing = exists
            ? await File.ReadAllTextAsync(fullPath, ct).ConfigureAwait(false)
            : string.Empty;

        var updated = Insert(existing, renderedRelease);
        if (exists && string.Equals(updated, existing, StringComparison.Ordinal))
        {
            return;
        }

        await ReplaceFileAsync(fullPath, updated, exists, ct).ConfigureAwait(false);
    }

    private static async Task ReplaceFileAsync(string fullPath, string content, bool targetExists, CancellationToken ct)
    {
        var tempName = $"{Path.GetFileName(fullPath)}.{Convert.ToHexString(RandomNumberGenerator.GetBytes(4))}.tmp";
        var tempPath = Path.Combine(Path.GetDirectoryName(fullPath)!, tempName);
        bool moved = false;
        try
        {
            await using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous))
            {
                var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(content);
                await stream.WriteAsync(bytes, ct).ConfigureAwait(false);
                await stream.FlushAsync(ct).ConfigureAwait(false);
            }

            if (targetExists && !OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(tempPath, File.GetUnixFileMode(fullPath));
            }

            ct.ThrowIfCancellationRequested();
            File.Move(tempPath, fullPath, overwrite: true);
            moved = true;
        }
        finally
        {
            if (!moved)
            {
                DeleteTempFile(tempPath);
            }
        }
    }

    private static void DeleteTempFile(string tempPath)
    {
        try
        {
            File.Delete(tempPath);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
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
