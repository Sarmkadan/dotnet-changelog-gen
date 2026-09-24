namespace DotnetChangelogGen.Models;

/// <summary>
/// An unparsed commit as read from a repository.
/// </summary>
/// <param name="Sha">Full commit SHA.</param>
/// <param name="Message">Complete commit message including body and footers.</param>
/// <param name="Author">Commit author name.</param>
/// <param name="Date">Commit author date.</param>
public sealed record RawCommit(
    string Sha,
    string Message,
    string Author,
    DateTimeOffset Date);
