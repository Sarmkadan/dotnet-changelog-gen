using DotnetChangelogGen;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen.Tests;

public sealed class VersionBumpInferrerTests
{
    [Fact]
    public void Infer_EmptyList_ReturnsNone()
    {
        Assert.Equal(VersionBump.None, VersionBumpInferrer.Infer([]));
    }

    [Theory]
    [InlineData("docs")]
    [InlineData("chore")]
    public void Infer_OnlyNonReleaseTypes_ReturnsNone(string type)
    {
        Assert.Equal(VersionBump.None, VersionBumpInferrer.Infer([Entry(type), Entry(type)]));
    }

    [Theory]
    [InlineData("fix")]
    [InlineData("perf")]
    [InlineData("revert")]
    public void Infer_PatchTypesOnly_ReturnsPatch(string type)
    {
        Assert.Equal(VersionBump.Patch, VersionBumpInferrer.Infer([Entry(type)]));
    }

    [Fact]
    public void Infer_FeatAndFix_ReturnsMinor()
    {
        Assert.Equal(VersionBump.Minor, VersionBumpInferrer.Infer([Entry("fix"), Entry("feat")]));
    }

    [Fact]
    public void Infer_UppercaseType_IsCaseInsensitive()
    {
        Assert.Equal(VersionBump.Minor, VersionBumpInferrer.Infer([Entry("FEAT")]));
    }

    [Theory]
    [InlineData("fix")]
    [InlineData("feat")]
    [InlineData("docs")]
    public void Infer_AnyBreakingEntry_ReturnsMajor(string type)
    {
        Assert.Equal(VersionBump.Major, VersionBumpInferrer.Infer([Entry(type, breaking: true)]));
    }

    [Fact]
    public void Infer_BreakingFixAmongOtherEntries_ReturnsMajor()
    {
        IReadOnlyList<ChangelogEntry> entries = [Entry("feat"), Entry("fix", breaking: true), Entry("docs")];

        Assert.Equal(VersionBump.Major, VersionBumpInferrer.Infer(entries));
    }

    [Theory]
    [InlineData("v1.2.0", "1.3.0")]
    [InlineData("1.2.0", "1.3.0")]
    public void InferNextVersion_Feat_BumpsMinor(string previousRef, string expected)
    {
        Assert.Equal(expected, VersionBumpInferrer.InferNextVersion(previousRef, [Entry("feat")]));
    }

    [Fact]
    public void InferNextVersion_Fix_BumpsPatch()
    {
        Assert.Equal("1.2.1", VersionBumpInferrer.InferNextVersion("1.2.0", [Entry("fix")]));
    }

    [Fact]
    public void InferNextVersion_Breaking_BumpsMajor()
    {
        Assert.Equal("2.0.0", VersionBumpInferrer.InferNextVersion("1.2.0", [Entry("feat", breaking: true)]));
    }

    [Fact]
    public void InferNextVersion_BreakingOnZeroMajor_BumpsMinor()
    {
        Assert.Equal("0.5.0", VersionBumpInferrer.InferNextVersion("0.4.1", [Entry("fix", breaking: true)]));
    }

    [Fact]
    public void InferNextVersion_NoneBump_KeepsVersion()
    {
        Assert.Equal("1.2.0", VersionBumpInferrer.InferNextVersion("1.2.0", [Entry("docs")]));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("release-candidate")]
    public void InferNextVersion_MissingOrNonSemverPreviousRef_ReturnsUnreleased(string? previousRef)
    {
        Assert.Equal("Unreleased", VersionBumpInferrer.InferNextVersion(previousRef, [Entry("feat")]));
    }

    [Fact]
    public void InferNextVersion_StablePrevious_Unchanged()
    {
        Assert.Equal("1.2.1", VersionBumpInferrer.InferNextVersion("v1.2.0", [Entry("fix")]));
    }

    [Theory]
    [InlineData("v1.3.0-rc.1", "fix", false, "1.3.0")]
    [InlineData("v1.3.0-rc.1", "feat", false, "1.3.0")]
    [InlineData("v1.3.1-rc.1", "feat", false, "1.4.0")]
    [InlineData("v2.0.0-beta.2", "feat", true, "2.0.0")]
    [InlineData("v2.1.0-beta.1", "feat", true, "3.0.0")]
    [InlineData("v0.5.0-alpha", "feat", true, "0.5.0")]
    [InlineData("v0.5.1-alpha", "feat", true, "0.6.0")]
    [InlineData("v1.3.0-rc.1", "chore", false, "1.3.0")]
    public void InferNextVersion_PreReleasePrevious_TargetsStableOfSameLine(
        string previousRef,
        string commitType,
        bool breaking,
        string expected)
    {
        Assert.Equal(expected, VersionBumpInferrer.InferNextVersion(previousRef, [Entry(commitType, breaking)]));
    }

    [Fact]
    public void InferNextVersion_MaxPatch_ThrowsOverflowException()
    {
        Assert.Throws<OverflowException>(() =>
            VersionBumpInferrer.InferNextVersion("1.0.2147483647", [Entry("fix")]));
    }

    private static ChangelogEntry Entry(string type, bool breaking = false)
    {
        var commit = new ConventionalCommit(
            Sha: "0123456789abcdef0123456789abcdef01234567",
            Type: type,
            Scope: null,
            Description: "dummy description",
            Body: null,
            IsBreaking: breaking,
            Footers: new Dictionary<string, string>(),
            Author: "Test Author",
            Date: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

        return new ChangelogEntry(commit, PullRequest: null);
    }
}
