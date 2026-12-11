using System.ComponentModel;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen.Tests;

public sealed class GitCommitSourceInvocationTests
{
    [Fact]
    public void BuildArguments_DisablesSignatureOutputAndForcesUtf8()
    {
        var args = GitCommitSource.BuildArguments("/r", "HEAD");

        Assert.True(HasConfigPair(args, "log.showSignature=false"));
        Assert.True(HasConfigPair(args, "i18n.logOutputEncoding=UTF-8"));

        var logIndex = args.ToList().IndexOf("log");
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i] == "-c")
            {
                Assert.True(i < logIndex, $"'-c' at index {i} must come before 'log' at index {logIndex}.");
            }
        }
    }

    [Fact]
    public void BuildArguments_RangeIsLastArgument()
    {
        var args = GitCommitSource.BuildArguments("/r", "v1..HEAD");

        Assert.Equal("v1..HEAD", args[^1]);
    }

    [Fact]
    public void BuildArguments_ContainsNoMergesAndFormat()
    {
        var args = GitCommitSource.BuildArguments("/r", "HEAD");

        Assert.Contains("--no-merges", args);
        Assert.Contains("--format=" + GitLogParser.Format, args);
    }

    [Fact]
    public async Task GetCommitsAsync_MissingExecutable_ThrowsInvalidOperationWithExecutableName()
    {
        var executable = "definitely-not-git-" + Guid.NewGuid().ToString("N");
        var repository = Path.Combine(Path.GetTempPath(), "dotnet-changelog-gen-invocation-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(repository);

        try
        {
            var source = new GitCommitSource(executable);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => source.GetCommitsAsync(repository, null, "HEAD"));

            Assert.Contains(executable, ex.Message);
            Assert.IsType<Win32Exception>(ex.InnerException);
        }
        finally
        {
            Directory.Delete(repository, recursive: true);
        }
    }

    private static bool HasConfigPair(IReadOnlyList<string> args, string pair)
    {
        for (var i = 0; i + 1 < args.Count; i++)
        {
            if (args[i] == "-c" && args[i + 1] == pair)
            {
                return true;
            }
        }

        return false;
    }
}
