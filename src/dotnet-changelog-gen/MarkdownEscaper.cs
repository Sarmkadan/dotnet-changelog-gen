using System.Text;

namespace DotnetChangelogGen;

/// <summary>
/// Escapes untrusted commit text so it renders as plain text inside a Markdown changelog bullet.
/// </summary>
internal static class MarkdownEscaper
{
    private const char Backtick = '`';
    private const char Backslash = '\\';

    /// <summary>
    /// Backslash-escapes Markdown and HTML metacharacters (<c>\ * _ [ ] &lt; &gt; |</c>) outside
    /// backtick-delimited code spans. Code spans are copied verbatim; a run of N backticks is closed by the
    /// next run of exactly N backticks, and an unclosed run is kept as literal text.
    /// </summary>
    /// <param name="text">The untrusted text to escape. Must not be <see langword="null"/>.</param>
    /// <returns>
    /// The escaped text, or <paramref name="text"/> itself when nothing needed escaping.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public static string EscapeInline(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        StringBuilder? builder = null;
        var index = 0;

        while (index < text.Length)
        {
            var current = text[index];

            if (current == Backtick)
            {
                var runLength = CountRun(text, index);
                var closeIndex = FindClosingRun(text, index + runLength, runLength);

                if (closeIndex >= 0)
                {
                    // Copy the whole code span verbatim.
                    var spanEnd = closeIndex + runLength;
                    builder?.Append(text, index, spanEnd - index);
                    index = spanEnd;
                    continue;
                }

                // Unclosed run: the backticks are plain text.
                builder?.Append(text, index, runLength);
                index += runLength;
                continue;
            }

            if (NeedsEscape(current))
            {
                builder ??= new StringBuilder(text.Length + 8).Append(text, 0, index);
                builder.Append(Backslash).Append(current);
            }
            else
            {
                builder?.Append(current);
            }

            index++;
        }

        return builder?.ToString() ?? text;
    }

    private static bool NeedsEscape(char c) =>
        c is Backslash or '*' or '_' or '[' or ']' or '<' or '>' or '|';

    private static int CountRun(string text, int start)
    {
        var end = start;
        while (end < text.Length && text[end] == Backtick)
        {
            end++;
        }

        return end - start;
    }

    /// <summary>
    /// Returns the index of the first backtick run of exactly <paramref name="runLength"/> at or after
    /// <paramref name="from"/>, or -1 when there is none.
    /// </summary>
    private static int FindClosingRun(string text, int from, int runLength)
    {
        var index = from;

        while (index < text.Length)
        {
            var next = text.IndexOf(Backtick, index);
            if (next < 0)
            {
                return -1;
            }

            var length = CountRun(text, next);
            if (length == runLength)
            {
                return next;
            }

            index = next + length;
        }

        return -1;
    }
}
