using DotnetChangelogGen.Models;

namespace DotnetChangelogGen;

/// <summary>
/// Groups changelog entries into ordered, titled sections according to <see cref="ChangelogOptions"/>.
/// </summary>
public static class ChangelogSectionGrouper
{
    /// <summary>
    /// Groups entries into sections. Breaking changes (when <see cref="ChangelogOptions.BreakingChangesSection"/>
    /// is set) come first, followed by sections in the order of <see cref="ChangelogOptions.Sections"/>, followed by
    /// the unknown-types section (when <see cref="ChangelogOptions.IncludeUnknownTypes"/> is set). Commit types are
    /// matched case-insensitively. Entries keep their input order within a section; empty sections are omitted.
    /// </summary>
    /// <param name="entries">Entries to group, in display order.</param>
    /// <param name="options">Section mapping and breaking/unknown-type settings.</param>
    /// <returns>Section titles paired with their entries, in display order.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="entries"/> or <paramref name="options"/> is <see langword="null"/>.</exception>
    public static IReadOnlyList<KeyValuePair<string, IReadOnlyList<ChangelogEntry>>> Group(
        IReadOnlyList<ChangelogEntry> entries,
        ChangelogOptions options)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(options);

        var typeToTitle = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (type, title) in options.Sections)
        {
            typeToTitle.TryAdd(type, title);
        }

        // Register every section title up front so that output order follows the rules above
        // regardless of which entries are present.
        var titles = new List<string>();
        if (options.BreakingChangesSection is { } breakingTitle)
        {
            titles.Add(breakingTitle);
        }

        foreach (var title in options.Sections.Values)
        {
            if (!titles.Contains(title))
            {
                titles.Add(title);
            }
        }

        if (options.IncludeUnknownTypes && !titles.Contains(options.UnknownTypesSection))
        {
            titles.Add(options.UnknownTypesSection);
        }

        var buckets = titles.ToDictionary(t => t, _ => new List<ChangelogEntry>(), StringComparer.Ordinal);

        foreach (var entry in entries)
        {
            if (options.BreakingChangesSection is not null && entry.Commit.IsBreaking)
            {
                buckets[options.BreakingChangesSection].Add(entry);
            }
            else if (typeToTitle.TryGetValue(entry.Commit.Type, out var title))
            {
                buckets[title].Add(entry);
            }
            else if (options.IncludeUnknownTypes)
            {
                buckets[options.UnknownTypesSection].Add(entry);
            }
        }

        return titles
            .Where(t => buckets[t].Count > 0)
            .Select(t => new KeyValuePair<string, IReadOnlyList<ChangelogEntry>>(t, buckets[t]))
            .ToList();
    }
}
