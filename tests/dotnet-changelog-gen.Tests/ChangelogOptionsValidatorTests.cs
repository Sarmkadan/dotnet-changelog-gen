using DotnetChangelogGen;

namespace DotnetChangelogGen.Tests;

public sealed class ChangelogOptionsValidatorTests
{
    [Fact]
    public void DefaultOptions_AreValid()
    {
        IReadOnlyList<string> errors = ChangelogOptionsValidator.Validate(new ChangelogOptions());

        Assert.Empty(errors);
        ChangelogOptionsValidator.ThrowIfInvalid(new ChangelogOptions());
    }

    [Fact]
    public void Validate_NullOptions_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ChangelogOptionsValidator.Validate(null!));
        Assert.Throws<ArgumentNullException>(() => ChangelogOptionsValidator.Warnings(null!));
        Assert.Throws<ArgumentNullException>(() => ChangelogOptionsValidator.ThrowIfInvalid(null!));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_RepositoryPathBlank_ReportsError(string? path)
    {
        var options = new ChangelogOptions { RepositoryPath = path! };

        Assert.Contains(ChangelogOptionsValidator.Validate(options), e => e.Contains("RepositoryPath"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void Validate_ToRefBlank_ReportsError(string? toRef)
    {
        var options = new ChangelogOptions { ToRef = toRef! };

        Assert.Contains(ChangelogOptionsValidator.Validate(options), e => e.Contains("ToRef"));
    }

    [Fact]
    public void Validate_FromRefWhitespace_ReportsError()
    {
        var options = new ChangelogOptions { FromRef = "  " };

        Assert.Contains(ChangelogOptionsValidator.Validate(options), e => e.Contains("FromRef must not be whitespace"));
    }

    [Fact]
    public void Validate_FromRefEqualsToRef_ReportsEmptyRange()
    {
        var options = new ChangelogOptions { FromRef = "v1.0.0", ToRef = "v1.0.0" };

        Assert.Contains(ChangelogOptionsValidator.Validate(options), e => e.Contains("empty range"));
    }

    [Fact]
    public void Validate_VersionWhitespace_ReportsError()
    {
        var options = new ChangelogOptions { Version = " " };

        Assert.Contains(ChangelogOptionsValidator.Validate(options), e => e.Contains("Version must not be whitespace"));
    }

    [Fact]
    public void Validate_UnreleasedWithReleaseDate_ReportsContradiction()
    {
        var options = new ChangelogOptions
        {
            Version = "Unreleased",
            ReleaseDate = new DateOnly(2026, 10, 24),
        };

        Assert.Contains(ChangelogOptionsValidator.Validate(options), e => e.Contains("'Unreleased' cannot have a ReleaseDate"));
    }

    [Fact]
    public void Validate_ReleaseDateWithoutVersion_ReportsError()
    {
        var options = new ChangelogOptions { ReleaseDate = new DateOnly(2026, 10, 24) };

        Assert.Contains(ChangelogOptionsValidator.Validate(options), e => e == "ReleaseDate requires Version");
    }

    [Fact]
    public void Validate_EmptySections_ReportsError()
    {
        var options = new ChangelogOptions { Sections = new Dictionary<string, string>() };

        Assert.Contains(ChangelogOptionsValidator.Validate(options), e => e.Contains("Sections must contain at least one entry"));
    }

    [Fact]
    public void Validate_NullSections_ReportsError()
    {
        var options = new ChangelogOptions { Sections = null! };

        Assert.Contains(ChangelogOptionsValidator.Validate(options), e => e.Contains("Sections must contain at least one entry"));
    }

    [Fact]
    public void Validate_BlankSectionKey_ReportsError()
    {
        var options = new ChangelogOptions
        {
            Sections = new Dictionary<string, string> { [" "] = "Added" },
        };

        Assert.Contains(ChangelogOptionsValidator.Validate(options), e => e.Contains("must not contain a null or whitespace commit type"));
    }

    [Fact]
    public void Validate_BlankSectionValue_ReportsError()
    {
        var options = new ChangelogOptions
        {
            Sections = new Dictionary<string, string> { ["feat"] = "" },
        };

        Assert.Contains(ChangelogOptionsValidator.Validate(options), e => e.Contains("Section title for commit type 'feat'"));
    }

    [Fact]
    public void Validate_SharedSectionTitleAcrossTypes_IsAllowed()
    {
        var options = new ChangelogOptions
        {
            Sections = new Dictionary<string, string> { ["feat"] = "Changes", ["fix"] = "Changes" },
        };

        Assert.Empty(ChangelogOptionsValidator.Validate(options));
    }

    [Fact]
    public void Validate_SectionTitleEqualToBreakingChangesSection_ReportsError()
    {
        var options = new ChangelogOptions
        {
            Sections = new Dictionary<string, string> { ["feat"] = "Breaking Changes" },
            BreakingChangesSection = "Breaking Changes",
        };

        Assert.Contains(ChangelogOptionsValidator.Validate(options), e => e.Contains("duplicates BreakingChangesSection"));
    }

    [Fact]
    public void Validate_SectionTitleEqualToUnknownTypesSection_ReportsError()
    {
        var options = new ChangelogOptions
        {
            Sections = new Dictionary<string, string> { ["feat"] = "Other" },
            UnknownTypesSection = "Other",
        };

        Assert.Contains(ChangelogOptionsValidator.Validate(options), e => e.Contains("duplicates UnknownTypesSection"));
    }

    [Fact]
    public void Validate_IncludeUnknownTypesWithBlankSection_ReportsError()
    {
        var options = new ChangelogOptions
        {
            IncludeUnknownTypes = true,
            UnknownTypesSection = "  ",
        };

        Assert.Contains(ChangelogOptionsValidator.Validate(options), e => e.Contains("UnknownTypesSection must not be null or whitespace"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    public void Validate_BlankBreakingChangesSection_ReportsError(string section)
    {
        var options = new ChangelogOptions { BreakingChangesSection = section };

        Assert.Contains(ChangelogOptionsValidator.Validate(options), e => e.Contains("BreakingChangesSection must not be empty or whitespace"));
    }

    [Fact]
    public void Validate_NullBreakingChangesSection_IsValid()
    {
        var options = new ChangelogOptions { BreakingChangesSection = null };

        Assert.Empty(ChangelogOptionsValidator.Validate(options));
    }

    [Fact]
    public void Validate_UnknownTypesSectionEqualToBreakingSection_ReportsErrorOnlyWhenIncluded()
    {
        var included = new ChangelogOptions
        {
            BreakingChangesSection = "Other",
            IncludeUnknownTypes = true,
            UnknownTypesSection = "Other",
        };
        var excluded = new ChangelogOptions
        {
            BreakingChangesSection = "Other",
            IncludeUnknownTypes = false,
            UnknownTypesSection = "Other",
        };

        Assert.Contains(ChangelogOptionsValidator.Validate(included), e => e.Contains("duplicates BreakingChangesSection"));
        Assert.DoesNotContain(ChangelogOptionsValidator.Validate(excluded), e => e.Contains("duplicates BreakingChangesSection"));
    }

    [Fact]
    public void Validate_SectionTitleWithLineBreak_ReportsError()
    {
        var options = new ChangelogOptions
        {
            Sections = new Dictionary<string, string> { ["feat"] = "Added\n" },
        };

        Assert.Contains(
            ChangelogOptionsValidator.Validate(options),
            e => e.Contains("'feat'") && e.Contains("line breaks"));
    }

    [Fact]
    public void Validate_BreakingChangesSectionWithLineBreak_ReportsError()
    {
        var options = new ChangelogOptions { BreakingChangesSection = "Breaking\r\nChanges" };

        Assert.Contains(ChangelogOptionsValidator.Validate(options), e => e.Contains("BreakingChangesSection must not contain line breaks"));
    }

    [Fact]
    public void Validate_SectionKeyWithSurroundingWhitespace_ReportsError()
    {
        var options = new ChangelogOptions
        {
            Sections = new Dictionary<string, string> { [" feat"] = "Added" },
        };

        Assert.Contains(ChangelogOptionsValidator.Validate(options), e => e.Contains("leading or trailing whitespace"));
    }

    [Fact]
    public void Validate_EmptySectionsAndBlankBreakingSection_ReportsBothErrors()
    {
        var options = new ChangelogOptions
        {
            Sections = new Dictionary<string, string>(),
            BreakingChangesSection = " ",
        };

        IReadOnlyList<string> errors = ChangelogOptionsValidator.Validate(options);

        Assert.Equal(2, errors.Count);
        Assert.Contains(errors, e => e.Contains("Sections must contain at least one entry"));
        Assert.Contains(errors, e => e.Contains("BreakingChangesSection must not be empty or whitespace"));
    }

    [Fact]
    public void Validate_CommitLinksWithoutRepositoryUrl_IsWarningNotError()
    {
        var options = new ChangelogOptions { IncludeCommitLinks = true, RepositoryUrl = null };

        Assert.DoesNotContain(ChangelogOptionsValidator.Validate(options), e => e.Contains("commit links"));

        string warning = Assert.Single(ChangelogOptionsValidator.Warnings(options));
        Assert.Equal(
            "IncludeCommitLinks is set but RepositoryUrl is null; commit links will be omitted",
            warning);
        ChangelogOptionsValidator.ThrowIfInvalid(options);
    }

    [Fact]
    public void Warnings_CommitLinksDisabled_NoWarning()
    {
        var options = new ChangelogOptions { IncludeCommitLinks = false, RepositoryUrl = null };

        Assert.Empty(ChangelogOptionsValidator.Warnings(options));
    }

    [Theory]
    [InlineData("github.com/owner/repo")]
    [InlineData("/owner/repo")]
    public void Validate_RelativeRepositoryUrl_ReportsError(string url)
    {
        var options = new ChangelogOptions { RepositoryUrl = new Uri(url, UriKind.Relative) };

        Assert.Contains(ChangelogOptionsValidator.Validate(options), e => e.Contains("RepositoryUrl must be an absolute http or https URL"));
    }

    [Theory]
    [InlineData("ftp://example.com/owner/repo")]
    [InlineData("ssh://git@github.com/owner/repo.git")]
    public void Validate_NonHttpRepositoryUrl_ReportsError(string url)
    {
        var options = new ChangelogOptions { RepositoryUrl = new Uri(url, UriKind.Absolute) };

        Assert.Contains(ChangelogOptionsValidator.Validate(options), e => e.Contains("RepositoryUrl must be an absolute http or https URL"));
    }

    [Fact]
    public void Validate_HttpsRepositoryUrl_IsValid()
    {
        var options = new ChangelogOptions { RepositoryUrl = new Uri("https://github.com/owner/repo") };

        Assert.Empty(ChangelogOptionsValidator.Validate(options));
    }

    [Fact]
    public void ThrowIfInvalid_MultipleErrors_JoinsThemWithSemicolon()
    {
        var options = new ChangelogOptions { RepositoryPath = "", ToRef = "" };

        ArgumentException ex = Assert.Throws<ArgumentException>(() => ChangelogOptionsValidator.ThrowIfInvalid(options));

        Assert.Equal(nameof(options), ex.ParamName);
        // ArgumentException appends " (Parameter 'options')" to the message, so match the joined errors as a prefix.
        Assert.StartsWith(
            string.Join("; ", ChangelogOptionsValidator.Validate(options)),
            ex.Message,
            StringComparison.Ordinal);
        Assert.Contains("RepositoryPath must not be null or whitespace; ToRef must not be null or whitespace", ex.Message);
    }
}
