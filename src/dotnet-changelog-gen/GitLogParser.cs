using System.Globalization;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen;

/// <summary>
/// Parses the output of <c>git log</c> produced with <see cref="Format"/> into <see cref="RawCommit"/> records.
/// </summary>
/// <remarks>
/// Records are separated by ASCII RS and fields by ASCII US, so commit messages containing newlines or quotes
/// survive the round trip without escaping.
/// </remarks>
public static class GitLogParser
{
    /// <summary>
    /// Separator placed after each commit record (ASCII RS, <c>0x1e</c>).
    /// </summary>
    public const string RecordSeparator = "\u001e";

    /// <summary>
    /// Separator placed between the fields of a commit record (ASCII US, <c>0x1f</c>).
    /// </summary>
    public const string FieldSeparator = "\u001f";

    /// <summary>
    /// The <c>--format</c> argument for <c>git log</c>: full SHA, author name, strict ISO-8601 author date and
    /// full message, each field followed by <see cref="FieldSeparator"/> and each record by <see cref="RecordSeparator"/>.
    /// </summary>
    public const string Format = "%H%x1f%an%x1f%aI%x1f%B%x1e";

    private const int ShaPrefixLength = 12;

    /// <summary>
    /// Parses raw <c>git log</c> output into commits.
    /// </summary>
    /// <param name="output">Standard output of <c>git log --format=<see cref="Format"/></c>.</param>
    /// <returns>Commits in the order they appear in <paramref name="output"/> (newest first for git).</returns>
    /// <exception cref="FormatException">
    /// A record has fewer than four fields, its SHA is empty, or its date is not a valid ISO-8601 timestamp.
    /// The message identifies the failing record by its zero-based index. A record with too few fields also
    /// includes up to the first 12 characters of its first field, with control characters replaced by <c>?</c>.
    /// </exception>
    public static IReadOnlyList<RawCommit> Parse(string output)
    {
        ArgumentNullException.ThrowIfNull(output);

        var commits = new List<RawCommit>();
        var records = output.Split(RecordSeparator);

        for (var index = 0; index < records.Length; index++)
        {
            // git terminates every record with a newline, so the next record starts with one.
            var record = records[index].TrimStart('\r', '\n');
            if (string.IsNullOrWhiteSpace(record))
            {
                continue;
            }

            // The limit keeps any FieldSeparator inside the message field (the last one) verbatim.
            var fields = record.Split(FieldSeparator, 4);
            if (fields.Length < 4)
            {
                throw new FormatException(
                    $"Record {index} (starting '{DescribeSha(fields[0])}') has {fields.Length} fields; " +
                    "expected 4 (sha, author, date, message).");
            }

            if (string.IsNullOrWhiteSpace(fields[0]))
            {
                throw new FormatException($"Record {index} has an empty commit SHA.");
            }

            var date = ParseDate(fields[2], index);
            var message = fields[3].TrimEnd('\r', '\n');

            commits.Add(new RawCommit(fields[0], message, fields[1], date));
        }

        return commits;
    }

    private static string DescribeSha(string value)
    {
        var prefix = value.Length > ShaPrefixLength ? value[..ShaPrefixLength] : value;
        return new string(prefix.Select(c => char.IsControl(c) ? '?' : c).ToArray());
    }

    private static DateTimeOffset ParseDate(string value, int recordIndex)
    {
        try
        {
            return DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        }
        catch (FormatException exception)
        {
            throw new FormatException(
                $"Record {recordIndex} has an invalid author date '{value}'.", exception);
        }
    }
}
