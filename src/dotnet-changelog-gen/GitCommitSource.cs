using System.ComponentModel;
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
    /// <remarks>
    /// Arguments are validated synchronously, so invalid input throws from this call rather than from the returned task.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// <paramref name="repositoryPath"/> or <paramref name="toRef"/> is null or whitespace, <paramref name="fromRef"/> is
    /// non-null and whitespace, or a ref starts with <c>'-'</c> (it would be parsed as a git option) or contains <c>".."</c>
    /// (the range operator is built by this class).
    /// </exception>
    /// <exception cref="DirectoryNotFoundException">
    /// <paramref name="repositoryPath"/> does not exist.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The git process could not be started or exited with a non-zero code. The message contains the exit code and stderr.
    /// </exception>
    public Task<IReadOnlyList<RawCommit>> GetCommitsAsync(
        string repositoryPath,
        string? fromRef,
        string toRef,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryPath, nameof(repositoryPath));
        ArgumentException.ThrowIfNullOrWhiteSpace(toRef, nameof(toRef));
        ValidateRef(toRef, nameof(toRef));

        if (fromRef is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(fromRef, nameof(fromRef));
            ValidateRef(fromRef, nameof(fromRef));
        }

        if (!Directory.Exists(repositoryPath))
        {
            throw new DirectoryNotFoundException($"Repository directory '{repositoryPath}' does not exist.");
        }

        var range = fromRef is null ? toRef : $"{fromRef}..{toRef}";

        return ReadCommitsAsync(repositoryPath, range, cancellationToken);
    }

    private static void ValidateRef(string gitRef, string paramName)
    {
        if (gitRef.StartsWith('-'))
        {
            throw new ArgumentException("Ref must not start with '-'", paramName);
        }

        if (gitRef.Contains("..", StringComparison.Ordinal))
        {
            throw new ArgumentException("Ref must not contain '..'", paramName);
        }
    }

    /// <summary>
    /// Builds the git argument list. Configuration overrides come first so they apply to <c>log</c>
    /// regardless of the caller's git config: signature verification output and non-UTF-8 log encodings
    /// would otherwise corrupt the formatted records.
    /// </summary>
    internal static IReadOnlyList<string> BuildArguments(string repositoryPath, string range)
    {
        return
        [
            "-c", "log.showSignature=false",
            "-c", "i18n.logOutputEncoding=UTF-8",
            "-c", "core.quotePath=false",
            "--no-pager",
            "-C", repositoryPath,
            "log",
            "--no-merges",
            "--no-color",
            $"--format={GitLogParser.Format}",
            range,
        ];
    }

    private async Task<IReadOnlyList<RawCommit>> ReadCommitsAsync(
        string repositoryPath,
        string range,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = _gitExecutable,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        foreach (var argument in BuildArguments(repositoryPath, range))
        {
            startInfo.ArgumentList.Add(argument);
        }

        startInfo.Environment["GIT_TERMINAL_PROMPT"] = "0";
        startInfo.Environment["LC_ALL"] = "C";

        Process? started;
        try
        {
            started = Process.Start(startInfo);
        }
        catch (Win32Exception ex)
        {
            throw new InvalidOperationException(
                $"Git executable '{_gitExecutable}' could not be started. Is git installed and on PATH?", ex);
        }

        using var process = started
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
