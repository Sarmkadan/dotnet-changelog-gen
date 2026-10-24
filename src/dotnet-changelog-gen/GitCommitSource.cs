using System.Diagnostics;
using System.Text;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen;

/// <summary>
/// Default <see cref="ICommitSource"/> that reads history by running the <c>git</c> CLI.
/// </summary>
public sealed class GitCommitSource : ICommitSource
{
    private readonly string _gitExecutable;

    /// <summary>
    /// Creates a commit source that invokes <paramref name="gitExecutable"/>.
    /// </summary>
    /// <param name="gitExecutable">Name or path of the git executable. Defaults to <c>git</c> resolved from <c>PATH</c>.</param>
    public GitCommitSource(string gitExecutable = "git")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gitExecutable);

        _gitExecutable = gitExecutable;
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">
    /// The git process could not be started or exited with a non-zero code. The message contains the exit code and stderr.
    /// </exception>
    public async Task<IReadOnlyList<RawCommit>> GetCommitsAsync(
        string repositoryPath,
        string? fromRef,
        string toRef,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(repositoryPath);
        ArgumentNullException.ThrowIfNull(toRef);

        var range = fromRef is null ? toRef : $"{fromRef}..{toRef}";

        var startInfo = new ProcessStartInfo
        {
            FileName = _gitExecutable,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            StandardOutputEncoding = Encoding.UTF8,
        };

        startInfo.ArgumentList.Add("-C");
        startInfo.ArgumentList.Add(repositoryPath);
        startInfo.ArgumentList.Add("log");
        startInfo.ArgumentList.Add("--no-merges");
        startInfo.ArgumentList.Add($"--format={GitLogParser.Format}");
        startInfo.ArgumentList.Add(range);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Failed to start '{_gitExecutable}'.");

        // Drain both pipes concurrently so a full stderr buffer cannot block the process.
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();

        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            KillQuietly(process);
            throw;
        }

        var stdout = await stdoutTask;
        var stderr = await stderrTask;

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"'{_gitExecutable} log' for range '{range}' in '{repositoryPath}' failed with exit code {process.ExitCode}: {stderr.Trim()}");
        }

        return GitLogParser.Parse(stdout);
    }

    private static void KillQuietly(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
            // The process exited between the check and the kill.
        }
    }
}
