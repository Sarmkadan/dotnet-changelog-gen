using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DotnetChangelogGen.Models;

namespace DotnetChangelogGen;

/// <summary>
/// Resolves pull requests for commits through the GitHub REST API
/// (<c>GET /repos/{owner}/{repository}/commits/{sha}/pulls</c>).
/// </summary>
/// <remarks>
/// The <see cref="HttpClient"/> is owned by the caller and is never disposed by this type.
/// </remarks>
public sealed class GitHubPullRequestProvider : IPullRequestProvider
{
    private const int MaxConcurrentRequests = 4;
    private const int ErrorBodySnippetLength = 512;
    private const int MaxErrorBodyBytes = 4_096;
    private const long MaxUnixSeconds = 253_402_300_799;
    private const int MinShaLength = 7;
    private const int MaxShaLength = 40;

    private static readonly Uri DefaultBaseAddress = new("https://api.github.com/");

    // \A and \z rather than ^ and $: '$' also matches before a trailing newline.
    private static readonly Regex NameSegmentPattern = new(@"\A[A-Za-z0-9_.-]+\z", RegexOptions.CultureInvariant);

    private readonly HttpClient _httpClient;
    private readonly string _owner;
    private readonly string _repository;

    /// <summary>
    /// Initializes a new instance of the <see cref="GitHubPullRequestProvider"/> class.
    /// </summary>
    /// <param name="httpClient">HTTP client used for requests. Its lifetime is managed by the caller.</param>
    /// <param name="owner">Repository owner (user or organization). Letters, digits, <c>_</c>, <c>.</c> and <c>-</c> only.</param>
    /// <param name="repository">Repository name. Letters, digits, <c>_</c>, <c>.</c> and <c>-</c> only.</param>
    /// <param name="token">Optional token sent as a bearer credential. When non-null it must not be whitespace.</param>
    /// <exception cref="ArgumentNullException"><paramref name="httpClient"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="owner"/> or <paramref name="repository"/> is null or whitespace, contains characters outside
    /// <c>[A-Za-z0-9_.-]</c>, or is <c>.</c> or <c>..</c> (these would alter the request path); or
    /// <paramref name="token"/> is non-null and whitespace.
    /// </exception>
    /// <remarks>
    /// All arguments are validated before <paramref name="httpClient"/> is modified, so a rejected call leaves it untouched.
    /// A <see cref="HttpClient.BaseAddress"/> without a trailing slash is given one, so a GitHub Enterprise Server base
    /// address such as <c>https://ghe.example.com/api/v3</c> keeps its path prefix.
    /// </remarks>
    public GitHubPullRequestProvider(HttpClient httpClient, string owner, string repository, string? token = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ValidateNameSegment(owner, nameof(owner));
        ValidateNameSegment(repository, nameof(repository));

        if (token is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(token, nameof(token));
        }

        ConfigureBaseAddress(httpClient);

        _httpClient = httpClient;
        _owner = owner;
        _repository = repository;

        SetHeader(_httpClient.DefaultRequestHeaders, "Accept", "application/vnd.github+json");
        SetHeader(_httpClient.DefaultRequestHeaders, "User-Agent", "dotnet-changelog-gen");
        SetHeader(_httpClient.DefaultRequestHeaders, "X-GitHub-Api-Version", "2022-11-28");

        if (token is not null)
        {
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Arguments are validated synchronously, so invalid input throws from this call rather than from the returned task.
    /// SHAs that differ only by letter case are treated as one commit; the result is keyed by the spelling that appeared first.
    /// An empty collection returns an empty dictionary without sending any request.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="commitShas"/> is null, or contains a null element.</exception>
    /// <exception cref="ArgumentException">
    /// An element of <paramref name="commitShas"/> is not 7 to 40 hexadecimal characters. The message includes the offending value.
    /// </exception>
    /// <exception cref="HttpRequestException">GitHub returned an unsuccessful status other than 404.</exception>
    public Task<IReadOnlyDictionary<string, PullRequestInfo>> GetPullRequestsAsync(
        IReadOnlyCollection<string> commitShas,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(commitShas);

        var shas = new List<string>(commitShas.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var sha in commitShas)
        {
            if (sha is null || !IsValidSha(sha))
            {
                throw new ArgumentException(
                    $"Commit SHA '{sha}' must be {MinShaLength} to {MaxShaLength} hexadecimal characters.",
                    nameof(commitShas));
            }

            if (seen.Add(sha))
            {
                shas.Add(sha);
            }
        }

        if (shas.Count == 0)
        {
            return Task.FromResult<IReadOnlyDictionary<string, PullRequestInfo>>(
                new Dictionary<string, PullRequestInfo>(StringComparer.Ordinal));
        }

        return GetPullRequestsCoreAsync(shas, cancellationToken);
    }

    private async Task<IReadOnlyDictionary<string, PullRequestInfo>> GetPullRequestsCoreAsync(
        IReadOnlyList<string> shas,
        CancellationToken cancellationToken)
    {
        // SemaphoreSlim holds no unmanaged handle unless AvailableWaitHandle is used, so it is not disposed
        // here; disposing it while lookups are still in flight could fault them.
        var throttle = new SemaphoreSlim(MaxConcurrentRequests);

        // The first real failure cancels the remaining lookups so they do not keep hitting a failing API.
        // Disposed only after every lookup has completed (the await below is inside this method).
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        ExceptionDispatchInfo? firstFailure = null;

        async Task<PullRequestInfo?> LookupAndFailFastAsync(string sha)
        {
            try
            {
                return await LookupAsync(sha, throttle, linked.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (!(ex is OperationCanceledException && linked.IsCancellationRequested))
            {
                Interlocked.CompareExchange(ref firstFailure, ExceptionDispatchInfo.Capture(ex), null);
                linked.Cancel();
                throw;
            }
        }

        var lookups = shas.Select(LookupAndFailFastAsync).ToArray();

        PullRequestInfo?[] results;
        try
        {
            results = await Task.WhenAll(lookups).ConfigureAwait(false);
        }
        catch when (firstFailure is not null)
        {
            // Surface the original failure rather than the TaskCanceledException of the cancelled lookups.
            firstFailure.Throw();
            throw;
        }

        var map = new Dictionary<string, PullRequestInfo>(StringComparer.Ordinal);
        for (var i = 0; i < shas.Count; i++)
        {
            if (results[i] is { } pullRequest)
            {
                map[shas[i]] = pullRequest;
            }
        }

        return map;
    }

    private async Task<PullRequestInfo?> LookupAsync(string sha, SemaphoreSlim throttle, CancellationToken cancellationToken)
    {
        await throttle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var path = $"repos/{Uri.EscapeDataString(_owner)}/{Uri.EscapeDataString(_repository)}" +
                       $"/commits/{Uri.EscapeDataString(sha)}/pulls";

            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);

            // 422 means GitHub does not know the SHA, e.g. a commit that was never pushed; it simply has no PR.
            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.UnprocessableEntity)
            {
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                if (IsRateLimited(response))
                {
                    throw CreateRateLimitException(response, sha);
                }

                var body = await ReadErrorBodyAsync(response.Content, cancellationToken).ConfigureAwait(false);
                throw new HttpRequestException(
                    $"GitHub API returned {(int)response.StatusCode} for commit {sha}: {Snippet(body)}",
                    null,
                    response.StatusCode);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            return ParseFirstPullRequest(document.RootElement, sha);
        }
        finally
        {
            throttle.Release();
        }
    }

    private static PullRequestInfo? ParseFirstPullRequest(JsonElement root, string sha)
    {
        if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0)
        {
            return null;
        }

        var pr = SelectPullRequest(root, sha);

        var number = ReadPullRequestNumber(pr, sha);
        var title = pr.TryGetProperty("title", out var titleElement) && titleElement.ValueKind == JsonValueKind.String
            ? titleElement.GetString() ?? string.Empty
            : string.Empty;

        // "ghost" is GitHub's placeholder for deleted accounts; user can be null for them.
        var author = "ghost";
        if (pr.TryGetProperty("user", out var user) &&
            user.ValueKind == JsonValueKind.Object &&
            user.TryGetProperty("login", out var login) &&
            login.GetString() is { Length: > 0 } login0)
        {
            author = login0;
        }

        var url = ReadHtmlUrl(pr, sha);

        var labels = new List<string>();
        if (pr.TryGetProperty("labels", out var labelElements) && labelElements.ValueKind == JsonValueKind.Array)
        {
            foreach (var label in labelElements.EnumerateArray())
            {
                if (label.TryGetProperty("name", out var name) && name.GetString() is { Length: > 0 } labelName)
                {
                    labels.Add(labelName);
                }
            }
        }

        return new PullRequestInfo(number, title, author, url, labels);
    }

    /// <summary>
    /// Picks the pull request that a commit was merged through. GitHub lists every pull request containing the commit,
    /// including open and abandoned ones, so an element whose <c>merge_commit_sha</c> matches the commit is preferred,
    /// then any merged pull request, then the first object.
    /// </summary>
    private static JsonElement SelectPullRequest(JsonElement array, string sha)
    {
        JsonElement? firstObject = null;
        JsonElement? firstMerged = null;

        foreach (var element in array.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            firstObject ??= element;

            if (!element.TryGetProperty("merged_at", out var mergedAt) || mergedAt.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            firstMerged ??= element;

            if (MergeCommitMatches(element, sha))
            {
                return element;
            }
        }

        return firstMerged ?? firstObject
            ?? throw new InvalidDataException(
                $"GitHub returned an unexpected pull request payload for commit {sha}: array contains no pull request object.");
    }

    private static bool MergeCommitMatches(JsonElement pr, string sha)
    {
        if (!pr.TryGetProperty("merge_commit_sha", out var element) || element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var mergeCommitSha = element.GetString();
        if (mergeCommitSha is null || !IsValidSha(mergeCommitSha))
        {
            return false;
        }

        return mergeCommitSha.StartsWith(sha, StringComparison.OrdinalIgnoreCase) ||
               sha.StartsWith(mergeCommitSha, StringComparison.OrdinalIgnoreCase);
    }

    private static int ReadPullRequestNumber(JsonElement pr, string sha)
    {
        if (!pr.TryGetProperty("number", out var element) ||
            element.ValueKind != JsonValueKind.Number ||
            !element.TryGetInt32(out var number))
        {
            throw new InvalidDataException(
                $"GitHub returned an unexpected pull request payload for commit {sha}: 'number' is missing or not an integer.");
        }

        return number;
    }

    private static Uri ReadHtmlUrl(JsonElement pr, string sha)
    {
        var htmlUrl = pr.TryGetProperty("html_url", out var element) && element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;

        if (string.IsNullOrEmpty(htmlUrl))
        {
            throw new InvalidDataException(
                $"GitHub returned an unexpected pull request payload for commit {sha}: 'html_url' is missing or empty.");
        }

        // Rooted paths such as "/owner/repo/pull/1" are absolute file URIs on Unix, hence the scheme check.
        if (!Uri.TryCreate(htmlUrl, UriKind.Absolute, out var url) ||
            (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidDataException(
                $"GitHub returned an unexpected pull request payload for commit {sha}: 'html_url' is not an absolute http(s) URI.");
        }

        return url;
    }

    /// <summary>
    /// Sets the default base address when none is configured, and otherwise appends a trailing slash to the path
    /// so that relative request paths resolve beneath it. Throws before any assignment when the address is unusable.
    /// </summary>
    private static void ConfigureBaseAddress(HttpClient httpClient)
    {
        var current = httpClient.BaseAddress;
        if (current is null)
        {
            httpClient.BaseAddress = DefaultBaseAddress;
            return;
        }

        if (!current.IsAbsoluteUri || current.Scheme is not ("http" or "https"))
        {
            throw new ArgumentException("httpClient.BaseAddress must be an absolute http or https URI.", nameof(httpClient));
        }

        if (!current.AbsolutePath.EndsWith('/'))
        {
            var builder = new UriBuilder(current)
            {
                Path = current.AbsolutePath + "/",
                Query = string.Empty,
                Fragment = string.Empty,
            };

            httpClient.BaseAddress = builder.Uri;
        }
    }

    private static void ValidateNameSegment(string value, string paramName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);

        if (!NameSegmentPattern.IsMatch(value) || value.All(c => c == '.'))
        {
            throw new ArgumentException(
                $"{paramName} must contain only ASCII letters, digits, '_', '.' and '-', and must not be '.' or '..'.",
                paramName);
        }
    }

    private static bool IsValidSha(string sha)
    {
        return sha.Length is >= MinShaLength and <= MaxShaLength && sha.All(char.IsAsciiHexDigit);
    }

    private static void SetHeader(HttpRequestHeaders headers, string name, string value)
    {
        headers.Remove(name);
        headers.TryAddWithoutValidation(name, value);
    }

    private static string Snippet(string body)
    {
        return body.Length <= ErrorBodySnippetLength
            ? body
            : body[..ErrorBodySnippetLength] + "...";
    }

    /// <summary>
    /// Reads at most <see cref="MaxErrorBodyBytes"/> bytes so that a misbehaving server cannot make the process buffer an unbounded body.
    /// </summary>
    private static async Task<string> ReadErrorBodyAsync(HttpContent content, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);

        var buffer = new byte[MaxErrorBodyBytes];
        var length = 0;
        while (length < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(length), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            length += read;
        }

        return Encoding.UTF8.GetString(buffer, 0, length);
    }

    private static bool IsRateLimited(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return true;
        }

        if (response.StatusCode != HttpStatusCode.Forbidden)
        {
            return false;
        }

        return FirstHeaderValue(response, "x-ratelimit-remaining") == "0" || response.Headers.RetryAfter is not null;
    }

    private HttpRequestException CreateRateLimitException(HttpResponseMessage response, string sha)
    {
        var resetText = ReadResetTime(response) is { } reset
            ? $"the limit resets at {reset.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)} UTC"
            : "the reset time is unknown";

        var tokenHint = _httpClient.DefaultRequestHeaders.Authorization is null
            ? " Pass a token to GitHubPullRequestProvider to raise the limit to 5,000 requests per hour."
            : string.Empty;

        return new HttpRequestException(
            $"GitHub API rate limit exceeded while looking up commit {sha}; {resetText}.{tokenHint}",
            null,
            response.StatusCode);
    }

    private static DateTimeOffset? ReadResetTime(HttpResponseMessage response)
    {
        if (long.TryParse(FirstHeaderValue(response, "x-ratelimit-reset"), NumberStyles.None, CultureInfo.InvariantCulture, out var unixSeconds) &&
            unixSeconds is >= 0 and <= MaxUnixSeconds)
        {
            return DateTimeOffset.FromUnixTimeSeconds(unixSeconds);
        }

        if (response.Headers.RetryAfter is { } retryAfter)
        {
            if (retryAfter.Delta is { } delta)
            {
                return DateTimeOffset.UtcNow + delta;
            }

            if (retryAfter.Date is { } date)
            {
                return date;
            }
        }

        return null;
    }

    private static string? FirstHeaderValue(HttpResponseMessage response, string name)
    {
        return response.Headers.TryGetValues(name, out var values) ? values.FirstOrDefault() : null;
    }
}
