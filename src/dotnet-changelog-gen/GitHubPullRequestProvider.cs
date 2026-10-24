using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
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

    private static readonly Uri DefaultBaseAddress = new("https://api.github.com/");

    private readonly HttpClient _httpClient;
    private readonly string _owner;
    private readonly string _repository;

    /// <summary>
    /// Initializes a new instance of the <see cref="GitHubPullRequestProvider"/> class.
    /// </summary>
    /// <param name="httpClient">HTTP client used for requests. Its lifetime is managed by the caller.</param>
    /// <param name="owner">Repository owner (user or organization).</param>
    /// <param name="repository">Repository name.</param>
    /// <param name="token">Optional token sent as a bearer credential.</param>
    public GitHubPullRequestProvider(HttpClient httpClient, string owner, string repository, string? token = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        ArgumentException.ThrowIfNullOrWhiteSpace(repository);

        _httpClient = httpClient;
        _owner = owner;
        _repository = repository;

        _httpClient.BaseAddress ??= DefaultBaseAddress;

        SetHeader(_httpClient.DefaultRequestHeaders, "Accept", "application/vnd.github+json");
        SetHeader(_httpClient.DefaultRequestHeaders, "User-Agent", "dotnet-changelog-gen");
        SetHeader(_httpClient.DefaultRequestHeaders, "X-GitHub-Api-Version", "2022-11-28");

        if (!string.IsNullOrWhiteSpace(token))
        {
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, PullRequestInfo>> GetPullRequestsAsync(
        IReadOnlyCollection<string> commitShas,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(commitShas);

        var shas = commitShas.Distinct(StringComparer.Ordinal).ToList();

        // SemaphoreSlim holds no unmanaged handle unless AvailableWaitHandle is used, so it is not disposed
        // here; disposing it while lookups are still in flight could fault them.
        var throttle = new SemaphoreSlim(MaxConcurrentRequests);

        var lookups = shas.Select(sha => LookupAsync(sha, throttle, cancellationToken)).ToArray();
        var results = await Task.WhenAll(lookups).ConfigureAwait(false);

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

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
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

        var pr = root[0];

        var number = pr.GetProperty("number").GetInt32();
        var title = pr.GetProperty("title").GetString() ?? string.Empty;

        // "ghost" is GitHub's placeholder for deleted accounts; user can be null for them.
        var author = "ghost";
        if (pr.TryGetProperty("user", out var user) &&
            user.ValueKind == JsonValueKind.Object &&
            user.TryGetProperty("login", out var login) &&
            login.GetString() is { Length: > 0 } login0)
        {
            author = login0;
        }

        var htmlUrl = pr.GetProperty("html_url").GetString()
            ?? throw new InvalidDataException($"Pull request for commit {sha} has no html_url.");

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

        return new PullRequestInfo(number, title, author, new Uri(htmlUrl), labels);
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
}
