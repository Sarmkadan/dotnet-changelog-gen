namespace DotnetChangelogGen.Tests;

public sealed class ChangelogFileUpdaterTests
{
    private const string NewRelease = "## [1.3.0] - 2026-09-24\n\n### Added\n\n- New bullet\n";

    private const string ExistingWithReleases =
        "# Changelog\n\n" +
        "All notable changes to this project will be documented in this file.\n\n" +
        "## [1.2.0] - 2026-08-01\n\n" +
        "### Fixed\n\n" +
        "- Old fix\n";

    [Fact]
    public void Insert_EmptyContent_CreatesTitleAndRelease()
    {
        string output = ChangelogFileUpdater.Insert(string.Empty, NewRelease);

        Assert.Equal("# Changelog\n\n" + NewRelease, output);
    }

    [Fact]
    public void Insert_ExistingReleases_PlacesNewReleaseAboveNewestAndKeepsTailIntact()
    {
        string output = ChangelogFileUpdater.Insert(ExistingWithReleases, NewRelease);

        string expected =
            "# Changelog\n\n" +
            "All notable changes to this project will be documented in this file.\n\n" +
            NewRelease +
            "\n" +
            "## [1.2.0] - 2026-08-01\n\n" +
            "### Fixed\n\n" +
            "- Old fix\n";
        Assert.Equal(expected, output);
    }

    [Fact]
    public void Insert_ExistingReleases_OldContentBelowNewReleaseIsByteIdentical()
    {
        string output = ChangelogFileUpdater.Insert(ExistingWithReleases, NewRelease);

        string oldTail = ExistingWithReleases[ExistingWithReleases.IndexOf("## [1.2.0]", StringComparison.Ordinal)..];
        Assert.EndsWith(oldTail, output, StringComparison.Ordinal);
    }

    [Fact]
    public void Insert_TitleWithoutReleaseHeading_AppendsReleaseAfterOneBlankLine()
    {
        const string existing = "# Changelog\n\nIntro paragraph.\n";

        string output = ChangelogFileUpdater.Insert(existing, NewRelease);

        Assert.Equal("# Changelog\n\nIntro paragraph.\n\n" + NewRelease, output);
    }

    [Fact]
    public void Insert_SameVersionAlreadyPresent_ReplacesOnlyThatSection()
    {
        const string existing =
            "# Changelog\n\n" +
            "## [1.3.0] - 2026-09-01\n\n" +
            "### Fixed\n\n" +
            "- Old bullet\n\n" +
            "## [1.2.0] - 2026-08-01\n\n" +
            "- Untouched bullet\n";

        string output = ChangelogFileUpdater.Insert(existing, NewRelease);

        Assert.Equal(
            "# Changelog\n\n" +
            NewRelease +
            "\n" +
            "## [1.2.0] - 2026-08-01\n\n" +
            "- Untouched bullet\n",
            output);
        Assert.DoesNotContain("Old bullet", output, StringComparison.Ordinal);
        Assert.Contains("- New bullet", output, StringComparison.Ordinal);
        Assert.Equal(1, CountOccurrences(output, "## [1.3.0]"));
    }

    [Fact]
    public void Insert_CrLfInput_ProducesOutputWithoutCarriageReturns()
    {
        const string existing = "# Changelog\r\n\r\nIntro.\r\n\r\n## [1.2.0] - 2026-08-01\r\n\r\n- Old\r\n";

        string output = ChangelogFileUpdater.Insert(existing, NewRelease);

        Assert.DoesNotContain('\r', output);
        Assert.Equal(
            "# Changelog\n\nIntro.\n\n" +
            NewRelease +
            "\n" +
            "## [1.2.0] - 2026-08-01\n\n- Old\n",
            output);
    }

    [Fact]
    public void Insert_FileWithUnreleasedSection_PlacesReleaseBelowUnreleased()
    {
        const string existing =
            "# Changelog\n\n" +
            "## [Unreleased]\n\n### Added\n- wip\n\n" +
            "## [1.2.0] - 2026-01-01\n\n- old\n";
        const string release = "## [1.3.0] - 2026-02-01\n\n### Fixed\n- x\n";

        string output = ChangelogFileUpdater.Insert(existing, release);

        Assert.Equal(
            "# Changelog\n\n" +
            "## [Unreleased]\n\n### Added\n- wip\n\n" +
            "## [1.3.0] - 2026-02-01\n\n### Fixed\n- x\n\n" +
            "## [1.2.0] - 2026-01-01\n\n- old\n",
            output);
    }

    [Fact]
    public void Insert_OnlyUnreleasedSection_AppendsReleaseAfterIt()
    {
        const string existing = "# Changelog\n\n## [Unreleased]\n\n- wip\n";

        string output = ChangelogFileUpdater.Insert(existing, NewRelease);

        Assert.Equal("# Changelog\n\n## [Unreleased]\n\n- wip\n\n" + NewRelease, output);
    }

    [Fact]
    public void Insert_LowercaseUnreleasedHeading_IsRecognised()
    {
        const string existing = "# Changelog\n\n## [unreleased]\n\n- wip\n";

        string output = ChangelogFileUpdater.Insert(existing, NewRelease);

        Assert.Equal("# Changelog\n\n## [unreleased]\n\n- wip\n\n" + NewRelease, output);
    }

    [Fact]
    public void Insert_UnreleasedRelease_ReplacesExistingUnreleasedSection()
    {
        const string existing =
            "# Changelog\n\n" +
            "## [Unreleased]\n\n### Added\n- wip\n\n" +
            "## [1.2.0] - 2026-01-01\n\n- old\n";
        const string release = "## [Unreleased]\n\n### Changed\n- real\n";

        string output = ChangelogFileUpdater.Insert(existing, release);

        Assert.Equal(
            "# Changelog\n\n" +
            "## [Unreleased]\n\n### Changed\n- real\n\n" +
            "## [1.2.0] - 2026-01-01\n\n- old\n",
            output);
        Assert.DoesNotContain("- wip", output, StringComparison.Ordinal);
        Assert.Equal(1, CountOccurrences(output, "## [Unreleased]"));
    }

    [Fact]
    public void Insert_PreambleH2WithoutBrackets_ReleaseGoesAboveFirstRealRelease()
    {
        const string existing = "# Changelog\n\n## About\n\ntext\n\n## [1.0.0] - 2026-01-01\n\n- a\n";

        string output = ChangelogFileUpdater.Insert(existing, NewRelease);

        Assert.Equal(
            "# Changelog\n\n## About\n\ntext\n\n" +
            NewRelease +
            "\n" +
            "## [1.0.0] - 2026-01-01\n\n- a\n",
            output);
    }

    [Fact]
    public void Insert_Twice_IsIdempotent()
    {
        const string existing =
            "# Changelog\n\n" +
            "## [Unreleased]\n\n### Added\n- wip\n\n" +
            "## [1.2.0] - 2026-01-01\n\n- old\n";
        const string release = "## [1.3.0] - 2026-02-01\n\n### Fixed\n- x\n";

        string once = ChangelogFileUpdater.Insert(existing, release);
        string twice = ChangelogFileUpdater.Insert(once, release);

        Assert.Equal(once, twice);
    }

    [Theory]
    [InlineData("## [1.3.0] - 2026-09-24\n\n- New bullet")]
    [InlineData("## [1.3.0] - 2026-09-24\n\n- New bullet\n")]
    [InlineData("## [1.3.0] - 2026-09-24\n\n- New bullet\n\n\n")]
    public void Insert_ReleaseWithoutOrWithTrailingNewlines_EndsWithExactlyOneNewline(string rendered)
    {
        string output = ChangelogFileUpdater.Insert(string.Empty, rendered);

        Assert.Equal("# Changelog\n\n## [1.3.0] - 2026-09-24\n\n- New bullet\n", output);
    }

    [Fact]
    public async Task UpdateFileAsync_MissingFile_CreatesFile()
    {
        string path = TempFilePath();
        try
        {
            await ChangelogFileUpdater.UpdateFileAsync(path, NewRelease);

            Assert.True(File.Exists(path));
            Assert.Equal("# Changelog\n\n" + NewRelease, await File.ReadAllTextAsync(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task UpdateFileAsync_ExistingFile_InsertsReleaseIntoContent()
    {
        string path = TempFilePath();
        try
        {
            await File.WriteAllTextAsync(path, ExistingWithReleases);

            await ChangelogFileUpdater.UpdateFileAsync(path, NewRelease);

            string content = await File.ReadAllTextAsync(path);
            Assert.Equal(ChangelogFileUpdater.Insert(ExistingWithReleases, NewRelease), content);
            Assert.Contains("## [1.3.0] - 2026-09-24", content, StringComparison.Ordinal);
            Assert.Contains("## [1.2.0] - 2026-08-01", content, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task UpdateFileAsync_WritesUtf8WithoutByteOrderMark()
    {
        string path = TempFilePath();
        try
        {
            const string release = "## [1.3.0] - 2026-09-24\n\n- Добавлена поддержка «кавычек» — ünïcödé\n";

            await ChangelogFileUpdater.UpdateFileAsync(path, release);

            byte[] bytes = await File.ReadAllBytesAsync(path);
            Assert.False(
                bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF,
                "The file must not start with a UTF-8 byte order mark.");
            Assert.Equal("# Changelog\n\n" + release, System.Text.Encoding.UTF8.GetString(bytes));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task UpdateFileAsync_UnchangedContent_DoesNotRewriteFile()
    {
        string dir = NewTempDirectory();
        try
        {
            string path = Path.Combine(dir, "CHANGELOG.md");
            await ChangelogFileUpdater.UpdateFileAsync(path, NewRelease);
            var stamp = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(path, stamp);

            await ChangelogFileUpdater.UpdateFileAsync(path, NewRelease);

            Assert.Equal(stamp, File.GetLastWriteTimeUtc(path));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task UpdateFileAsync_Success_LeavesNoTempFiles()
    {
        string dir = NewTempDirectory();
        try
        {
            string path = Path.Combine(dir, "CHANGELOG.md");
            await File.WriteAllTextAsync(path, ExistingWithReleases);

            await ChangelogFileUpdater.UpdateFileAsync(path, NewRelease);

            Assert.Single(Directory.GetFiles(dir));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task UpdateFileAsync_MissingParentDirectory_CreatesIt()
    {
        string dir = NewTempDirectory();
        try
        {
            string path = Path.Combine(dir, "a", "b", "CHANGELOG.md");

            await ChangelogFileUpdater.UpdateFileAsync(path, NewRelease);

            Assert.Equal("# Changelog\n\n" + NewRelease, await File.ReadAllTextAsync(path));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task UpdateFileAsync_PreCancelledToken_ThrowsAndLeavesFileUntouched()
    {
        string dir = NewTempDirectory();
        try
        {
            string path = Path.Combine(dir, "CHANGELOG.md");
            await File.WriteAllTextAsync(path, ExistingWithReleases);
            byte[] before = await File.ReadAllBytesAsync(path);
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            await Assert.ThrowsAsync<OperationCanceledException>(
                () => ChangelogFileUpdater.UpdateFileAsync(path, NewRelease, cts.Token));

            Assert.Equal(before, await File.ReadAllBytesAsync(path));
            Assert.Single(Directory.GetFiles(dir));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task UpdateFileAsync_WhitespaceRelease_ThrowsBeforeTouchingFile()
    {
        string dir = NewTempDirectory();
        try
        {
            string path = Path.Combine(dir, "nested", "CHANGELOG.md");

            await Assert.ThrowsAsync<ArgumentException>(() => ChangelogFileUpdater.UpdateFileAsync(path, "   "));

            Assert.False(File.Exists(path));
            Assert.False(Directory.Exists(Path.Combine(dir, "nested")));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task UpdateFileAsync_ReadOnlyTarget_ThrowsAndLeavesNoTempFile()
    {
        string dir = NewTempDirectory();
        string path = Path.Combine(dir, "CHANGELOG.md");
        try
        {
            await File.WriteAllTextAsync(path, ExistingWithReleases);
            File.SetAttributes(path, FileAttributes.ReadOnly);

            Exception? thrown = await Record.ExceptionAsync(() => ChangelogFileUpdater.UpdateFileAsync(path, NewRelease));

            // Where the move succeeds (e.g. POSIX rename on a writable directory) there is no failure to assert.
            if (thrown is not null)
            {
                Assert.True(thrown is UnauthorizedAccessException or IOException, thrown.ToString());
            }

            Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
            Directory.Delete(dir, recursive: true);
        }
    }

    private static string TempFilePath() =>
        Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".md");

    private static string NewTempDirectory()
    {
        string dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static int CountOccurrences(string text, string value)
    {
        int count = 0;
        int index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }
}
