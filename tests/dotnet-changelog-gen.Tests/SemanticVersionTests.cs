using DotnetChangelogGen;

namespace DotnetChangelogGen.Tests;

public sealed class SemanticVersionTests
{
    [Theory]
    [InlineData("1.2.3", 1, 2, 3, null)]
    [InlineData("v1.2.3", 1, 2, 3, null)]
    [InlineData("1.2.3-beta.1", 1, 2, 3, "beta.1")]
    [InlineData("1.2.3+build.5", 1, 2, 3, null)]
    [InlineData("v1.2.3-rc.1+build.5", 1, 2, 3, "rc.1")]
    public void TryParse_ValidInput_YieldsParts(string input, int major, int minor, int patch, string? preRelease)
    {
        bool ok = SemanticVersion.TryParse(input, out SemanticVersion version);

        Assert.True(ok);
        Assert.Equal(major, version.Major);
        Assert.Equal(minor, version.Minor);
        Assert.Equal(patch, version.Patch);
        Assert.Equal(preRelease, version.PreRelease);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1.2")]
    [InlineData("1.2.3.4")]
    [InlineData("a.b.c")]
    [InlineData("-1.0.0")]
    [InlineData("1.2.3-")]
    public void TryParse_InvalidInput_ReturnsFalse(string? input)
    {
        bool ok = SemanticVersion.TryParse(input, out SemanticVersion version);

        Assert.False(ok);
        Assert.Equal(default, version);
    }

    [Theory]
    [InlineData("1.2")]
    [InlineData("a.b.c")]
    [InlineData("1.2.3-")]
    public void Parse_InvalidInput_ThrowsFormatExceptionContainingInput(string input)
    {
        FormatException ex = Assert.Throws<FormatException>(() => SemanticVersion.Parse(input));

        Assert.Contains(input, ex.Message);
    }

    [Fact]
    public void BumpMajor_ResetsMinorAndPatch()
    {
        Assert.Equal(new SemanticVersion(2, 0, 0), SemanticVersion.Parse("1.4.2").BumpMajor());
    }

    [Fact]
    public void BumpMinor_ResetsPatch()
    {
        Assert.Equal(new SemanticVersion(1, 5, 0), SemanticVersion.Parse("1.4.2").BumpMinor());
    }

    [Fact]
    public void BumpPatch_IncrementsPatch()
    {
        Assert.Equal(new SemanticVersion(1, 4, 3), SemanticVersion.Parse("1.4.2").BumpPatch());
    }

    [Theory]
    [InlineData("1.4.2-beta.1", "2.0.0")]
    [InlineData("1.4.2-beta.1", "1.5.0")]
    [InlineData("1.4.2-beta.1", "1.4.3")]
    public void Bump_PreRelease_ClearsPreRelease(string input, string expected)
    {
        SemanticVersion source = SemanticVersion.Parse(input);
        SemanticVersion bumped = expected switch
        {
            "2.0.0" => source.BumpMajor(),
            "1.5.0" => source.BumpMinor(),
            _ => source.BumpPatch(),
        };

        Assert.Null(bumped.PreRelease);
        Assert.Equal(expected, bumped.ToString());
    }

    [Theory]
    [InlineData("1.0.0", "1.0.1")]
    [InlineData("1.0.1", "1.1.0")]
    [InlineData("1.1.0", "2.0.0")]
    [InlineData("1.0.0-alpha", "1.0.0-alpha.1")]
    [InlineData("1.0.0-alpha.1", "1.0.0-beta")]
    [InlineData("1.0.0-beta", "1.0.0")]
    [InlineData("1.0.0-alpha.2", "1.0.0-alpha.10")]
    public void CompareTo_OrdersByPrecedence(string lower, string higher)
    {
        SemanticVersion left = SemanticVersion.Parse(lower);
        SemanticVersion right = SemanticVersion.Parse(higher);

        Assert.True(left.CompareTo(right) < 0);
        Assert.True(right.CompareTo(left) > 0);
    }

    [Theory]
    [InlineData("1.2.3")]
    [InlineData("1.2.3-rc.1")]
    public void ToString_RoundTripsParsedVersion(string input)
    {
        Assert.Equal(input, SemanticVersion.Parse(input).ToString());
    }

    [Fact]
    public void Equality_IgnoresVPrefixAndBuildMetadata()
    {
        Assert.Equal(SemanticVersion.Parse("1.2.3"), SemanticVersion.Parse("v1.2.3"));
        Assert.Equal(SemanticVersion.Parse("1.2.3"), SemanticVersion.Parse("1.2.3+build.5"));
    }
}
