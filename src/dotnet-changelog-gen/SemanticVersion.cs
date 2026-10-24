using System.Globalization;

namespace DotnetChangelogGen;

/// <summary>
/// A semantic version following SemVer 2.0 precedence rules.
/// </summary>
/// <param name="Major">Major version number.</param>
/// <param name="Minor">Minor version number.</param>
/// <param name="Patch">Patch version number.</param>
/// <param name="PreRelease">Dot-separated pre-release identifiers (e.g. <c>beta.1</c>); <see langword="null"/> for a release.</param>
public readonly record struct SemanticVersion(int Major, int Minor, int Patch, string? PreRelease = null) : IComparable<SemanticVersion>
{
    /// <summary>
    /// Tries to parse a version such as <c>1.2.3</c>, <c>v1.2.3</c> or <c>1.2.3-beta.1</c>.
    /// Build metadata after <c>+</c> is ignored.
    /// </summary>
    /// <param name="value">The text to parse.</param>
    /// <param name="result">The parsed version when successful; otherwise the default value.</param>
    /// <returns><see langword="true"/> when the text is a valid version; otherwise <see langword="false"/>.</returns>
    public static bool TryParse(string? value, out SemanticVersion result)
    {
        result = default;

        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        var text = value;
        if (text[0] == 'v')
        {
            text = text[1..];
        }

        int plus = text.IndexOf('+');
        if (plus >= 0)
        {
            text = text[..plus];
        }

        string? preRelease = null;
        int dash = text.IndexOf('-');
        if (dash >= 0)
        {
            preRelease = text[(dash + 1)..];
            text = text[..dash];

            if (!IsValidPreRelease(preRelease))
            {
                return false;
            }
        }

        var parts = text.Split('.');
        if (parts.Length != 3
            || !TryParseNumber(parts[0], out int major)
            || !TryParseNumber(parts[1], out int minor)
            || !TryParseNumber(parts[2], out int patch))
        {
            return false;
        }

        result = new SemanticVersion(major, minor, patch, preRelease);
        return true;
    }

    /// <summary>
    /// Parses a version such as <c>1.2.3</c>, <c>v1.2.3</c> or <c>1.2.3-beta.1</c>.
    /// </summary>
    /// <param name="value">The text to parse.</param>
    /// <returns>The parsed version.</returns>
    /// <exception cref="FormatException">The text is not a valid semantic version.</exception>
    public static SemanticVersion Parse(string value)
    {
        if (!TryParse(value, out SemanticVersion result))
        {
            throw new FormatException($"'{value}' is not a valid semantic version.");
        }

        return result;
    }

    /// <summary>
    /// Returns the next major version, resetting minor, patch and pre-release.
    /// </summary>
    /// <returns>The bumped version.</returns>
    public SemanticVersion BumpMajor() => new(Major + 1, 0, 0);

    /// <summary>
    /// Returns the next minor version, resetting patch and pre-release.
    /// </summary>
    /// <returns>The bumped version.</returns>
    public SemanticVersion BumpMinor() => new(Major, Minor + 1, 0);

    /// <summary>
    /// Returns the next patch version, clearing pre-release.
    /// </summary>
    /// <returns>The bumped version.</returns>
    public SemanticVersion BumpPatch() => new(Major, Minor, Patch + 1);

    /// <inheritdoc />
    public int CompareTo(SemanticVersion other)
    {
        int result = Major.CompareTo(other.Major);
        if (result != 0)
        {
            return result;
        }

        result = Minor.CompareTo(other.Minor);
        if (result != 0)
        {
            return result;
        }

        result = Patch.CompareTo(other.Patch);
        if (result != 0)
        {
            return result;
        }

        // A release ranks above any pre-release of the same numeric version.
        if (PreRelease is null)
        {
            return other.PreRelease is null ? 0 : 1;
        }

        if (other.PreRelease is null)
        {
            return -1;
        }

        return ComparePreRelease(PreRelease, other.PreRelease);
    }

    /// <inheritdoc />
    public override string ToString() =>
        PreRelease is null
            ? $"{Major}.{Minor}.{Patch}"
            : $"{Major}.{Minor}.{Patch}-{PreRelease}";

    private static bool TryParseNumber(string part, out int number)
    {
        // NumberStyles.None rejects signs and whitespace; SemVer forbids leading zeros.
        if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out number))
        {
            return false;
        }

        return part.Length == 1 || part[0] != '0';
    }

    private static bool IsValidPreRelease(string preRelease)
    {
        foreach (string identifier in preRelease.Split('.'))
        {
            if (identifier.Length == 0 || !identifier.All(IsIdentifierChar))
            {
                return false;
            }

            if (IsNumeric(identifier) && identifier.Length > 1 && identifier[0] == '0')
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsIdentifierChar(char c) =>
        char.IsAsciiLetterOrDigit(c) || c == '-';

    private static bool IsNumeric(string identifier) =>
        identifier.All(char.IsAsciiDigit);

    private static int ComparePreRelease(string left, string right)
    {
        string[] leftIds = left.Split('.');
        string[] rightIds = right.Split('.');

        int count = Math.Min(leftIds.Length, rightIds.Length);
        for (int i = 0; i < count; i++)
        {
            int result = CompareIdentifier(leftIds[i], rightIds[i]);
            if (result != 0)
            {
                return result;
            }
        }

        // A larger set of fields has higher precedence when all preceding fields are equal.
        return leftIds.Length.CompareTo(rightIds.Length);
    }

    private static int CompareIdentifier(string left, string right)
    {
        bool leftNumeric = IsNumeric(left);
        bool rightNumeric = IsNumeric(right);

        if (leftNumeric && rightNumeric)
        {
            // Without leading zeros, a longer numeric identifier is always larger.
            int byLength = left.Length.CompareTo(right.Length);
            return byLength != 0 ? byLength : string.CompareOrdinal(left, right);
        }

        // Numeric identifiers have lower precedence than alphanumeric ones.
        if (leftNumeric != rightNumeric)
        {
            return leftNumeric ? -1 : 1;
        }

        return string.CompareOrdinal(left, right);
    }
}
