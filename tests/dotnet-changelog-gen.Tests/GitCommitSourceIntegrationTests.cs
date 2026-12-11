using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen.Tests;

public sealed class GitCommitSourceIntegrationTests
{
    // xUnit 2.5.3 has no dynamic skip, so each test returns early when git is not installed.
    private static readonly bool GitAvailable = ProbeGit();

    [Fact]
    public async Task GetCommitsAsync_NullFromRef_ReturnsAllCommitsNewestFirst()
    {
        if (!GitAvailable) { return; }

        using var repo = new TempRepo();
        repo.Commit("feat: one");
        repo.Commit("fix: two");
        repo.Commit("docs: three");

        var commits = await new GitCommitSource().GetCommitsAsync(repo.Path, null, "HEAD");

        Assert.Equal(["docs: three", "fix: two", "feat: one"], commits.Select(c => c.Message));
        Assert.All(commits, c => Assert.Matches("^[0-9a-f]{40}$", c.Sha));
        Assert.All(commits, c => Assert.Equal("Test User", c.Author));
    }

    [Fact]
    public async Task GetCommitsAsync_TagToHead_ReturnsOnlyCommitsAfterTag()
    {
        if (!GitAvailable) { return; }

        using var repo = new TempRepo();
        repo.Commit("feat: one");
        repo.Tag("v1.0.0");
        repo.Commit("fix: two");
        repo.Commit("docs: three");

        var commits = await new GitCommitSource().GetCommitsAsync(repo.Path, "v1.0.0", "HEAD");

        Assert.Equal(2, commits.Count);
        Assert.DoesNotContain(commits, c => c.Message == "feat: one");
    }

    [Fact]
    public async Task GetCommitsAsync_MergeCommit_IsExcluded()
    {
        if (!GitAvailable) { return; }

        using var repo = new TempRepo();
        repo.Commit("feat: base");
        repo.Git("checkout", "-q", "-b", "topic");
        repo.Commit("feat: topic work");
        repo.Git("checkout", "-q", "main");
        repo.Git("merge", "--no-ff", "-q", "-m", "Merge branch 'topic'", "topic");

        var commits = await new GitCommitSource().GetCommitsAsync(repo.Path, null, "HEAD");

        Assert.Equal(2, commits.Count);
        Assert.DoesNotContain(commits, c => c.Message.StartsWith("Merge", StringComparison.Ordinal));
    }

    [Fact]
    public async Task GetCommitsAsync_MultiLineUnicodeMessage_PreservedExactly()
    {
        if (!GitAvailable) { return; }

        const string message = "feat(ui): привіт 🎉\n\nbody line 1\nbody line 2\n\nRefs: #7";
        using var repo = new TempRepo();
        repo.Commit(message);

        var commits = await new GitCommitSource().GetCommitsAsync(repo.Path, null, "HEAD");

        Assert.Single(commits);
        Assert.Equal(message, commits[0].Message);
    }

    [Fact]
    public async Task GetCommitsAsync_UnknownRef_ThrowsInvalidOperationWithExitCodeAndRange()
    {
        if (!GitAvailable) { return; }

        using var repo = new TempRepo();
        repo.Commit("feat: one");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => new GitCommitSource().GetCommitsAsync(repo.Path, "no-such-tag", "HEAD"));

        Assert.Contains("exit code", ex.Message);
        Assert.Contains("no-such-tag..HEAD", ex.Message);
    }

    [Fact]
    public async Task GetCommitsAsync_EmptyRange_ReturnsEmptyList()
    {
        if (!GitAvailable) { return; }

        using var repo = new TempRepo();
        repo.Commit("feat: one");
        repo.Tag("v1.0.0");

        var commits = await new GitCommitSource().GetCommitsAsync(repo.Path, "v1.0.0", "HEAD");

        Assert.Empty(commits);
    }

    [Fact]
    public async Task GetCommitsAsync_PreCancelledToken_ThrowsOperationCanceled()
    {
        if (!GitAvailable) { return; }

        using var repo = new TempRepo();
        repo.Commit("feat: one");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new GitCommitSource().GetCommitsAsync(repo.Path, null, "HEAD", cts.Token));
    }

    [Fact]
    public async Task GetCommitsAsync_CommitDate_CarriesOffset()
    {
        if (!GitAvailable) { return; }

        using var repo = new TempRepo();
        repo.Commit("feat: dated", authorDate: "2026-03-04T05:06:07+02:00");

        var commits = await new GitCommitSource().GetCommitsAsync(repo.Path, null, "HEAD");

        Assert.Single(commits);
        Assert.Equal(DateTimeOffset.Parse("2026-03-04T05:06:07+02:00", System.Globalization.CultureInfo.InvariantCulture), commits[0].Date);
        Assert.Equal(TimeSpan.FromHours(2), commits[0].Date.Offset);
    }

    private static bool ProbeGit()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = "git",
                ArgumentList = { "--version" },
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            });

            if (process is null)
            {
                return false;
            }

            process.StandardOutput.ReadToEnd();
            process.StandardError.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode == 0;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Creates a throw-away git repository under the system temp path and deletes it on dispose.
    /// </summary>
    private sealed class TempRepo : IDisposable
    {
        public TempRepo()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dotnet-changelog-gen-git-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);

            Git("init", "-q", "-b", "main");
            Git("config", "user.name", "Test User");
            Git("config", "user.email", "test@example.com");
            Git("config", "commit.gpgsign", "false");
            Git("config", "tag.gpgsign", "false");
        }

        public string Path { get; }

        public void Commit(string message, string? authorDate = null)
        {
            var environment = authorDate is null
                ? null
                : new Dictionary<string, string> { ["GIT_AUTHOR_DATE"] = authorDate };

            Run(["commit", "-q", "--allow-empty", "-F", "-"], stdin: message, environment);
        }

        public void Tag(string name)
        {
            Git("tag", name);
        }

        public string Git(params string[] args)
        {
            return Run(args, stdin: null, environment: null);
        }

        private string Run(string[] args, string? stdin, IReadOnlyDictionary<string, string>? environment)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "git",
                WorkingDirectory = Path,
                RedirectStandardInput = stdin is not null,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };

            if (stdin is not null)
            {
                startInfo.StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
            }

            foreach (var argument in args)
            {
                startInfo.ArgumentList.Add(argument);
            }

            if (environment is not null)
            {
                foreach (var (key, value) in environment)
                {
                    startInfo.Environment[key] = value;
                }
            }

            using var process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("Failed to start 'git'.");

            if (stdin is not null)
            {
                process.StandardInput.Write(stdin);
                process.StandardInput.Close();
            }

            // Drain both pipes before waiting so neither can block the child process.
            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();
            process.WaitForExit();

            var stdout = stdoutTask.GetAwaiter().GetResult();
            var stderr = stderrTask.GetAwaiter().GetResult();

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"git {string.Join(' ', args)} failed with exit code {process.ExitCode}: {stderr.Trim()}");
            }

            return stdout.TrimEnd('\r', '\n');
        }

        public void Dispose()
        {
            if (!Directory.Exists(Path))
            {
                return;
            }

            // Git marks pack and object files read-only, which Directory.Delete cannot remove on Windows.
            foreach (var file in Directory.EnumerateFiles(Path, "*", SearchOption.AllDirectories))
            {
                System.IO.File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(Path, recursive: true);
        }
    }
}
