using DotnetChangelogGen.Models;

namespace DotnetChangelogGen.Tests;

public sealed class GitCommitSourceGuardTests
{
    // Never resolved on PATH, so the valid-input tests do not depend on git being installed.
    private const string MissingExecutable = "dotnet-changelog-gen-no-such-git-executable";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_NullOrWhitespaceExecutable_ThrowsArgumentException(string? gitExecutable)
    {
        Assert.ThrowsAny<ArgumentException>(() => new GitCommitSource(gitExecutable!));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \t")]
    public void GetCommitsAsync_NullOrWhitespaceRepositoryPath_ThrowsArgumentException(string? repositoryPath)
    {
        var source = new GitCommitSource(MissingExecutable);

        var ex = Assert.ThrowsAny<ArgumentException>(() => Start(source, repositoryPath!, null, "HEAD"));

        Assert.Equal("repositoryPath", ex.ParamName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \t")]
    public void GetCommitsAsync_NullOrWhitespaceToRef_ThrowsArgumentException(string? toRef)
    {
        using var repository = new TempDirectory();
        var source = new GitCommitSource(MissingExecutable);

        var ex = Assert.ThrowsAny<ArgumentException>(() => Start(source, repository.Path, null, toRef!));

        Assert.Equal("toRef", ex.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void GetCommitsAsync_WhitespaceFromRef_ThrowsArgumentExceptionWithParamName(string fromRef)
    {
        using var repository = new TempDirectory();
        var source = new GitCommitSource(MissingExecutable);

        var ex = Assert.ThrowsAny<ArgumentException>(() => Start(source, repository.Path, fromRef, "HEAD"));

        Assert.Equal("fromRef", ex.ParamName);
    }

    [Theory]
    [InlineData("-")]
    [InlineData("--output=/tmp/pwned")]
    [InlineData("-v1.0.0")]
    public void GetCommitsAsync_FromRefStartingWithDash_ThrowsArgumentExceptionWithParamName(string fromRef)
    {
        using var repository = new TempDirectory();
        var source = new GitCommitSource(MissingExecutable);

        var ex = Assert.Throws<ArgumentException>(() => Start(source, repository.Path, fromRef, "HEAD"));

        Assert.Equal("fromRef", ex.ParamName);
        Assert.StartsWith("Ref must not start with '-'", ex.Message);
    }

    [Theory]
    [InlineData("-")]
    [InlineData("--upload-pack=evil")]
    [InlineData("-HEAD")]
    public void GetCommitsAsync_ToRefStartingWithDash_ThrowsArgumentExceptionWithParamName(string toRef)
    {
        using var repository = new TempDirectory();
        var source = new GitCommitSource(MissingExecutable);

        var ex = Assert.Throws<ArgumentException>(() => Start(source, repository.Path, null, toRef));

        Assert.Equal("toRef", ex.ParamName);
        Assert.StartsWith("Ref must not start with '-'", ex.Message);
    }

    [Theory]
    [InlineData("v1..v2")]
    [InlineData("..HEAD")]
    [InlineData("HEAD..")]
    [InlineData("a...b")]
    public void GetCommitsAsync_FromRefContainingRangeOperator_ThrowsArgumentExceptionWithParamName(string fromRef)
    {
        using var repository = new TempDirectory();
        var source = new GitCommitSource(MissingExecutable);

        var ex = Assert.Throws<ArgumentException>(() => Start(source, repository.Path, fromRef, "HEAD"));

        Assert.Equal("fromRef", ex.ParamName);
        Assert.StartsWith("Ref must not contain '..'", ex.Message);
    }

    [Theory]
    [InlineData("v1..v2")]
    [InlineData("HEAD..")]
    public void GetCommitsAsync_ToRefContainingRangeOperator_ThrowsArgumentExceptionWithParamName(string toRef)
    {
        using var repository = new TempDirectory();
        var source = new GitCommitSource(MissingExecutable);

        var ex = Assert.Throws<ArgumentException>(() => Start(source, repository.Path, null, toRef));

        Assert.Equal("toRef", ex.ParamName);
        Assert.StartsWith("Ref must not contain '..'", ex.Message);
    }

    [Fact]
    public void GetCommitsAsync_MissingRepositoryDirectory_ThrowsDirectoryNotFoundExceptionSynchronously()
    {
        var missing = Path.Combine(Path.GetTempPath(), "dotnet-changelog-gen-missing-" + Guid.NewGuid().ToString("N"));
        var source = new GitCommitSource(MissingExecutable);

        Assert.Throws<DirectoryNotFoundException>(() => Start(source, missing, null, "HEAD"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("v1.0.0")]
    public async Task GetCommitsAsync_ValidArguments_PassGuardsAndFailOnlyInsideProcessStart(string? fromRef)
    {
        using var repository = new TempDirectory();
        var source = new GitCommitSource(MissingExecutable);
        Task<IReadOnlyList<RawCommit>>? task = null;

        var syncException = Record.Exception(() => { task = source.GetCommitsAsync(repository.Path, fromRef, "HEAD"); });

        Assert.Null(syncException);
        Assert.NotNull(task);

        // The guards passed, so any failure comes from starting the missing executable, not from validation.
        var asyncException = await Record.ExceptionAsync(() => task!);

        Assert.NotNull(asyncException);
        Assert.IsNotType<ArgumentException>(asyncException);
        Assert.IsNotType<DirectoryNotFoundException>(asyncException);
    }

    // Invokes the Task-returning API for its synchronous side effects only, so the xUnit analyzers
    // do not mistake these synchronous-throw assertions for async ones.
    private static void Start(GitCommitSource source, string repositoryPath, string? fromRef, string toRef)
    {
        _ = source.GetCommitsAsync(repositoryPath, fromRef, toRef);
    }

    /// <summary>
    /// Creates a real directory under the system temp path and deletes it on dispose.
    /// </summary>
    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dotnet-changelog-gen-guard-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}
