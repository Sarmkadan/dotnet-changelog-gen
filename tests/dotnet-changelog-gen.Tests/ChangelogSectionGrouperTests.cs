using DotnetChangelogGen;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen.Tests;

public sealed class ChangelogSectionGrouperTests
{
    [Fact]
    public void Group_FeatFixFeat_ReturnsAddedThenFixedInOriginalOrder()
    {
        var entries = new[]
        {
            Entry("feat", "first feature"),
            Entry("fix", "a fix"),
            Entry("feat", "second feature"),
        };

        var sections = ChangelogSectionGrouper.Group(entries, new ChangelogOptions());

        Assert.Equal(new[] { "Added", "Fixed" }, Titles(sections));
        Assert.Equal(new[] { "first feature", "second feature" }, Descriptions(sections[0]));
        Assert.Equal(new[] { "a fix" }, Descriptions(sections[1]));
    }

    [Fact]
    public void Group_UnknownTypeWithDefaults_IsDropped()
    {
        var entries = new[] { Entry("chore", "tidy up") };

        var sections = ChangelogSectionGrouper.Group(entries, new ChangelogOptions());

        Assert.Empty(sections);
    }

    [Fact]
    public void Group_UnknownTypeWithIncludeUnknownTypes_GoesToOtherLast()
    {
        var entries = new[]
        {
            Entry("chore", "tidy up"),
            Entry("feat", "a feature"),
            Entry("fix", "a fix"),
        };
        var options = new ChangelogOptions { IncludeUnknownTypes = true };

        var sections = ChangelogSectionGrouper.Group(entries, options);

        Assert.Equal(new[] { "Added", "Fixed", "Other" }, Titles(sections));
        Assert.Equal(new[] { "tidy up" }, Descriptions(sections[2]));
    }

    [Fact]
    public void Group_CustomUnknownTypesSection_UsesThatTitle()
    {
        var entries = new[] { Entry("chore", "tidy up") };
        var options = new ChangelogOptions
        {
            IncludeUnknownTypes = true,
            UnknownTypesSection = "Miscellaneous",
        };

        var sections = ChangelogSectionGrouper.Group(entries, options);

        Assert.Equal(new[] { "Miscellaneous" }, Titles(sections));
        Assert.Equal(new[] { "tidy up" }, Descriptions(sections[0]));
    }

    [Fact]
    public void Group_BreakingEntry_GoesFirstAndNotDuplicatedInTypeSection()
    {
        var entries = new[]
        {
            Entry("feat", "normal feature"),
            Entry("feat", "breaking feature", breaking: true),
            Entry("fix", "a fix"),
        };

        var sections = ChangelogSectionGrouper.Group(entries, new ChangelogOptions());

        Assert.Equal(new[] { "Breaking Changes", "Added", "Fixed" }, Titles(sections));
        Assert.Equal(new[] { "breaking feature" }, Descriptions(sections[0]));
        Assert.Equal(new[] { "normal feature" }, Descriptions(sections[1]));
        Assert.DoesNotContain(sections[1].Value, e => e.Commit.Description == "breaking feature");
    }

    [Fact]
    public void Group_BreakingChangesSectionNull_KeepsBreakingEntryInTypeSection()
    {
        var entries = new[]
        {
            Entry("feat", "breaking feature", breaking: true),
            Entry("fix", "a fix"),
        };
        var options = new ChangelogOptions { BreakingChangesSection = null };

        var sections = ChangelogSectionGrouper.Group(entries, options);

        Assert.Equal(new[] { "Added", "Fixed" }, Titles(sections));
        Assert.Equal(new[] { "breaking feature" }, Descriptions(sections[0]));
    }

    [Fact]
    public void Group_CustomSections_DriveTitlesAndOrder()
    {
        // Insertion order of the mapping defines display order: fix before feat flips the default.
        var options = new ChangelogOptions
        {
            Sections = new Dictionary<string, string>
            {
                ["fix"] = "Bug Fixes",
                ["feat"] = "Features",
            },
        };
        var entries = new[]
        {
            Entry("feat", "a feature"),
            Entry("fix", "a fix"),
        };

        var sections = ChangelogSectionGrouper.Group(entries, options);

        Assert.Equal(new[] { "Bug Fixes", "Features" }, Titles(sections));
        Assert.Equal(new[] { "a fix" }, Descriptions(sections[0]));
        Assert.Equal(new[] { "a feature" }, Descriptions(sections[1]));
    }

    [Fact]
    public void Group_TypeMatchingIsCaseInsensitive()
    {
        var entries = new[] { Entry("Feat", "capitalised feature") };

        var sections = ChangelogSectionGrouper.Group(entries, new ChangelogOptions());

        Assert.Equal(new[] { "Added" }, Titles(sections));
        Assert.Equal(new[] { "capitalised feature" }, Descriptions(sections[0]));
    }

    [Fact]
    public void Group_EmptyInput_ReturnsEmptyList()
    {
        var sections = ChangelogSectionGrouper.Group(Array.Empty<ChangelogEntry>(), new ChangelogOptions());

        Assert.Empty(sections);
    }

    [Fact]
    public void Group_SectionsWithoutEntries_AreOmitted()
    {
        var entries = new[] { Entry("docs", "readme update") };

        var sections = ChangelogSectionGrouper.Group(entries, new ChangelogOptions());

        Assert.Equal(new[] { "Documentation" }, Titles(sections));
    }

    private static ChangelogEntry Entry(string type, string description, bool breaking = false)
    {
        var commit = new ConventionalCommit(
            Sha: "abcdef1234567890",
            Type: type,
            Scope: null,
            Description: description,
            Body: null,
            IsBreaking: breaking,
            Footers: new Dictionary<string, string>(),
            Author: "Test Author",
            Date: DateTimeOffset.UnixEpoch);

        return new ChangelogEntry(commit, PullRequest: null);
    }

    private static string[] Titles(IReadOnlyList<KeyValuePair<string, IReadOnlyList<ChangelogEntry>>> sections) =>
        sections.Select(s => s.Key).ToArray();

    private static string[] Descriptions(KeyValuePair<string, IReadOnlyList<ChangelogEntry>> section) =>
        section.Value.Select(e => e.Commit.Description).ToArray();
}
