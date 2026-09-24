namespace DotnetChangelogGen.Models;

/// <summary>
/// A commit message parsed according to the Conventional Commits specification.
/// </summary>
/// <param name="Sha">Full commit SHA.</param>
/// <param name="Type">Commit type, e.g. <c>feat</c>, <c>fix</c>, <c>chore</c>.</param>
/// <param name="Scope">Optional scope in parentheses after the type; <see langword="null"/> when absent.</param>
/// <param name="Description">Short description following the colon.</param>
/// <param name="Body">Optional free-form body; <see langword="null"/> when absent.</param>
/// <param name="IsBreaking">
/// <see langword="true"/> when the header carries a <c>!</c> marker or a <c>BREAKING CHANGE</c> footer is present.
/// </param>
/// <param name="Footers">Footer tokens and values (e.g. <c>Refs</c>, <c>Reviewed-by</c>, <c>BREAKING CHANGE</c>).</param>
/// <param name="Author">Commit author name.</param>
/// <param name="Date">Commit author date.</param>
public sealed record ConventionalCommit(
    string Sha,
    string Type,
    string? Scope,
    string Description,
    string? Body,
    bool IsBreaking,
    IReadOnlyDictionary<string, string> Footers,
    string Author,
    DateTimeOffset Date);
