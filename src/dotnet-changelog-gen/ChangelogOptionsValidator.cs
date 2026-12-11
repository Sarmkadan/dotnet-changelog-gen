namespace DotnetChangelogGen;

/// <summary>
/// Checks a <see cref="ChangelogOptions"/> instance for contradictions and missing values before generation starts.
/// </summary>
/// <remarks>
/// <see cref="Validate"/> returns errors only: an empty list means the options are usable.
/// Advisory messages that do not block generation are returned by <see cref="Warnings"/> instead, so that
/// default options (which enable commit links but have no <see cref="ChangelogOptions.RepositoryUrl"/>) stay valid.
/// <see cref="ThrowIfInvalid"/> throws only for errors and ignores warnings.
/// </remarks>
public static class ChangelogOptionsValidator
{
    private const string CommitLinkWarning =
        "IncludeCommitLinks is set but RepositoryUrl is null; commit links will be omitted";

    /// <summary>
    /// Validates <paramref name="options"/> and returns one human-readable message per error.
    /// </summary>
    /// <param name="options">The options to check.</param>
    /// <returns>Error messages; an empty list when the options are valid.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    public static IReadOnlyList<string> Validate(ChangelogOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(options.RepositoryPath))
        {
            errors.Add("RepositoryPath must not be null or whitespace");
        }

        ValidateRefs(options, errors);
        ValidateVersion(options, errors);
        ValidateSections(options, errors);

        if (options.IncludeUnknownTypes)
        {
            if (string.IsNullOrWhiteSpace(options.UnknownTypesSection))
            {
                errors.Add("UnknownTypesSection must not be null or whitespace when IncludeUnknownTypes is set");
            }
            else if (ContainsLineBreak(options.UnknownTypesSection))
            {
                errors.Add("UnknownTypesSection must not contain line breaks");
            }

            // Unknown types grouped under the breaking-changes heading would mix unrelated entries.
            if (options.BreakingChangesSection is not null
                && string.Equals(options.BreakingChangesSection, options.UnknownTypesSection, StringComparison.Ordinal))
            {
                errors.Add("UnknownTypesSection duplicates BreakingChangesSection");
            }
        }

        if (options.RepositoryUrl is { } url && (!url.IsAbsoluteUri
            || (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps)))
        {
            errors.Add($"RepositoryUrl must be an absolute http or https URL, but was '{url}'");
        }

        return errors;
    }

    /// <summary>
    /// Returns advisory messages about options that are valid but will produce reduced output.
    /// </summary>
    /// <param name="options">The options to check.</param>
    /// <returns>Warning messages; an empty list when there is nothing to warn about.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    public static IReadOnlyList<string> Warnings(ChangelogOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var warnings = new List<string>();

        if (options.IncludeCommitLinks && options.RepositoryUrl is null)
        {
            warnings.Add(CommitLinkWarning);
        }

        return warnings;
    }

    /// <summary>
    /// Throws when <see cref="Validate"/> reports any error. Warnings from <see cref="Warnings"/> do not throw.
    /// </summary>
    /// <param name="options">The options to check.</param>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="options"/> has one or more errors. The message joins all errors with <c>"; "</c>.
    /// </exception>
    public static void ThrowIfInvalid(ChangelogOptions options)
    {
        IReadOnlyList<string> errors = Validate(options);
        if (errors.Count > 0)
        {
            throw new ArgumentException(string.Join("; ", errors), nameof(options));
        }
    }

    private static void ValidateRefs(ChangelogOptions options, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(options.ToRef))
        {
            errors.Add("ToRef must not be null or whitespace");
        }

        if (options.FromRef is not null && string.IsNullOrWhiteSpace(options.FromRef))
        {
            errors.Add("FromRef must not be whitespace; use null to start from the first commit");
        }

        if (!string.IsNullOrWhiteSpace(options.FromRef)
            && !string.IsNullOrWhiteSpace(options.ToRef)
            && string.Equals(options.FromRef, options.ToRef, StringComparison.Ordinal))
        {
            errors.Add($"FromRef and ToRef are both '{options.ToRef}', which makes an empty range");
        }
    }

    private static void ValidateVersion(ChangelogOptions options, List<string> errors)
    {
        if (options.Version is not null && string.IsNullOrWhiteSpace(options.Version))
        {
            errors.Add("Version must not be whitespace; use null to infer it");
        }

        if (options.Version == "Unreleased" && options.ReleaseDate is not null)
        {
            errors.Add("Version 'Unreleased' cannot have a ReleaseDate");
        }

        if (options.ReleaseDate is not null && options.Version is null)
        {
            errors.Add("ReleaseDate requires Version");
        }
    }

    private static void ValidateSections(ChangelogOptions options, List<string> errors)
    {
        ValidateBreakingChangesSection(options, errors);

        if (options.Sections is null || options.Sections.Count == 0)
        {
            errors.Add("Sections must contain at least one entry");
            return;
        }

        foreach (KeyValuePair<string, string> section in options.Sections)
        {
            if (string.IsNullOrWhiteSpace(section.Key))
            {
                errors.Add("Sections must not contain a null or whitespace commit type");
            }
            else if (section.Key != section.Key.Trim())
            {
                // Commit types are matched literally, so padded keys would never match and their section stays empty.
                errors.Add($"Section commit type '{section.Key}' must not have leading or trailing whitespace");
            }

            if (string.IsNullOrWhiteSpace(section.Value))
            {
                errors.Add($"Section title for commit type '{section.Key}' must not be null or whitespace");
                continue;
            }

            // Titles are written as Markdown headings, so a line break would inject extra lines.
            if (ContainsLineBreak(section.Value))
            {
                errors.Add($"Section title for commit type '{section.Key}' must not contain line breaks");
            }

            // Two commit types may share one title; the grouper merges them. A title that collides with the
            // breaking-changes or unknown-types section would merge unrelated entries, so it is rejected.
            if (options.BreakingChangesSection is not null
                && string.Equals(section.Value, options.BreakingChangesSection, StringComparison.Ordinal))
            {
                errors.Add($"Section title '{section.Value}' for commit type '{section.Key}' duplicates BreakingChangesSection");
            }

            if (string.Equals(section.Value, options.UnknownTypesSection, StringComparison.Ordinal))
            {
                errors.Add($"Section title '{section.Value}' for commit type '{section.Key}' duplicates UnknownTypesSection");
            }
        }
    }

    // BreakingChangesSection is null to disable the section; an empty or whitespace title would still render a heading.
    private static void ValidateBreakingChangesSection(ChangelogOptions options, List<string> errors)
    {
        if (options.BreakingChangesSection is not { } title)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            errors.Add("BreakingChangesSection must not be empty or whitespace; use null to disable the section");
        }
        else if (ContainsLineBreak(title))
        {
            errors.Add("BreakingChangesSection must not contain line breaks");
        }
    }

    private static bool ContainsLineBreak(string value) => value.Contains('\n') || value.Contains('\r');
}
