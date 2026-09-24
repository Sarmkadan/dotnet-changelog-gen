namespace DotnetChangelogGen.Models;

/// <summary>
/// A single line in the changelog: one parsed commit plus optional pull request enrichment.
/// </summary>
/// <param name="Commit">The parsed conventional commit.</param>
/// <param name="PullRequest">Associated pull request, or <see langword="null"/> when none was resolved.</param>
public sealed record ChangelogEntry(
    ConventionalCommit Commit,
    PullRequestInfo? PullRequest);

/// <summary>
/// One release section of a changelog, ready to be rendered.
/// </summary>
/// <param name="Version">Release version string, e.g. <c>1.3.0</c>, or <c>Unreleased</c>.</param>
/// <param name="Date">Release date, or <see langword="null"/> for unreleased changes.</param>
/// <param name="Sections">
/// Entries grouped by human-readable section title (e.g. <c>Added</c>, <c>Fixed</c>) in display order.
/// </param>
/// <param name="HasBreakingChanges"><see langword="true"/> when any entry is a breaking change.</param>
public sealed record ChangelogRelease(
    string Version,
    DateOnly? Date,
    IReadOnlyList<KeyValuePair<string, IReadOnlyList<ChangelogEntry>>> Sections,
    bool HasBreakingChanges);
