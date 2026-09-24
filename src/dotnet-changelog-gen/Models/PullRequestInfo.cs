namespace DotnetChangelogGen.Models;

/// <summary>
/// Metadata about the GitHub pull request that introduced a commit.
/// </summary>
/// <param name="Number">Pull request number.</param>
/// <param name="Title">Pull request title.</param>
/// <param name="Author">GitHub login of the author.</param>
/// <param name="Url">Web URL of the pull request.</param>
/// <param name="Labels">Labels attached to the pull request.</param>
public sealed record PullRequestInfo(
    int Number,
    string Title,
    string Author,
    Uri Url,
    IReadOnlyList<string> Labels);
