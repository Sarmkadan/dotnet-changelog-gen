namespace DotnetChangelogGen;

/// <summary>
/// Configuration for a single changelog generation run.
/// </summary>
public sealed class ChangelogOptions
{
    /// <summary>
    /// Default mapping from conventional commit type to changelog section title, in display order.
    /// Types not present here are excluded from the output unless <see cref="IncludeUnknownTypes"/> is set.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> DefaultSections = new Dictionary<string, string>
    {
        ["feat"] = "Added",
        ["fix"] = "Fixed",
        ["perf"] = "Performance",
        ["revert"] = "Reverted",
        ["docs"] = "Documentation",
    };

    /// <summary>Local path of the git repository. Defaults to the current directory.</summary>
    public string RepositoryPath { get; set; } = ".";

    /// <summary>Exclusive lower bound of the commit range (usually the previous release tag). <see langword="null"/> means from the first commit.</summary>
    public string? FromRef { get; set; }

    /// <summary>Inclusive upper bound of the commit range. Defaults to <c>HEAD</c>.</summary>
    public string ToRef { get; set; } = "HEAD";

    /// <summary>
    /// Version label for the release heading. When <see langword="null"/> the generator infers the next
    /// semantic version from <see cref="FromRef"/> and the change set, or falls back to <c>Unreleased</c>.
    /// </summary>
    public string? Version { get; set; }

    /// <summary>Release date for the heading. Defaults to today (UTC) when <see cref="Version"/> is set.</summary>
    public DateOnly? ReleaseDate { get; set; }

    /// <summary>Mapping from commit type to section title. Defaults to <see cref="DefaultSections"/>.</summary>
    public IReadOnlyDictionary<string, string> Sections { get; set; } = DefaultSections;

    /// <summary>Title of the section that collects breaking changes. Set to <see langword="null"/> to inline them in their type section.</summary>
    public string? BreakingChangesSection { get; set; } = "Breaking Changes";

    /// <summary>When <see langword="true"/>, commit types absent from <see cref="Sections"/> are placed under <see cref="UnknownTypesSection"/>.</summary>
    public bool IncludeUnknownTypes { get; set; }

    /// <summary>Section title for unknown commit types when <see cref="IncludeUnknownTypes"/> is on.</summary>
    public string UnknownTypesSection { get; set; } = "Other";

    /// <summary>Base web URL of the repository (e.g. <c>https://github.com/owner/repo</c>), used to build commit and PR links.</summary>
    public Uri? RepositoryUrl { get; set; }

    /// <summary>Append a short-SHA link to each entry. Requires <see cref="RepositoryUrl"/>.</summary>
    public bool IncludeCommitLinks { get; set; } = true;

    /// <summary>Append <c>(#123)</c> pull request references to entries that have one.</summary>
    public bool IncludePullRequestLinks { get; set; } = true;

    /// <summary>Append <c>@author</c> to entries resolved from a pull request.</summary>
    public bool IncludeAuthors { get; set; } = true;

    /// <summary>Render the commit scope as a bold prefix, e.g. <c>**api:**</c>.</summary>
    public bool IncludeScope { get; set; } = true;

    /// <summary>Skip commits whose message does not follow the Conventional Commits format instead of failing.</summary>
    public bool IgnoreNonConventionalCommits { get; set; } = true;
}
