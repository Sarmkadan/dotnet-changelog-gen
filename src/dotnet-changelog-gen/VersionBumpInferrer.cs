using DotnetChangelogGen.Models;

namespace DotnetChangelogGen;

/// <summary>
/// The size of a version change implied by a set of changelog entries.
/// </summary>
public enum VersionBump
{
    /// <summary>No release-worthy changes.</summary>
    None,

    /// <summary>Backward-compatible fixes.</summary>
    Patch,

    /// <summary>Backward-compatible new features.</summary>
    Minor,

    /// <summary>Breaking changes.</summary>
    Major,
}

/// <summary>
/// Infers the semantic version bump and the next version from changelog entries.
/// </summary>
public static class VersionBumpInferrer
{
    /// <summary>
    /// Determines the largest version bump implied by the entries.
    /// </summary>
    /// <param name="entries">The changelog entries to inspect.</param>
    /// <returns>
    /// <see cref="VersionBump.Major"/> when any commit is breaking; otherwise <see cref="VersionBump.Minor"/> for
    /// <c>feat</c> commits; otherwise <see cref="VersionBump.Patch"/> for <c>fix</c>, <c>perf</c> or <c>revert</c>
    /// commits; otherwise <see cref="VersionBump.None"/>.
    /// </returns>
    public static VersionBump Infer(IReadOnlyList<ChangelogEntry> entries)
    {
        if (entries.Any(e => e.Commit.IsBreaking))
        {
            return VersionBump.Major;
        }

        if (entries.Any(e => IsType(e, "feat")))
        {
            return VersionBump.Minor;
        }

        if (entries.Any(e => IsType(e, "fix") || IsType(e, "perf") || IsType(e, "revert")))
        {
            return VersionBump.Patch;
        }

        return VersionBump.None;
    }

    /// <summary>
    /// Computes the version that the entries would release, starting from the previous release.
    /// </summary>
    /// <param name="previousRef">The previous release tag or version, such as <c>v1.2.0</c>; may be <see langword="null"/>.</param>
    /// <param name="entries">The changelog entries since <paramref name="previousRef"/>.</param>
    /// <returns>
    /// <c>Unreleased</c> when <paramref name="previousRef"/> is missing or not a valid version. Otherwise the bumped
    /// version without a leading <c>v</c>. A breaking change on a <c>0.x.y</c> version bumps the minor number.
    /// </returns>
    public static string InferNextVersion(string? previousRef, IReadOnlyList<ChangelogEntry> entries)
    {
        if (!SemanticVersion.TryParse(previousRef, out SemanticVersion previous))
        {
            return "Unreleased";
        }

        VersionBump bump = Infer(entries);
        SemanticVersion next = bump switch
        {
            VersionBump.Major when previous.Major < 1 => previous.BumpMinor(),
            VersionBump.Major => previous.BumpMajor(),
            VersionBump.Minor => previous.BumpMinor(),
            VersionBump.Patch => previous.BumpPatch(),
            _ => previous,
        };

        return next.ToString();
    }

    private static bool IsType(ChangelogEntry entry, string type) =>
        string.Equals(entry.Commit.Type, type, StringComparison.OrdinalIgnoreCase);
}
