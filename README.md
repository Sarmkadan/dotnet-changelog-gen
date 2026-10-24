# dotnet-changelog-gen

Auto-generate changelogs from conventional commits and GitHub PRs.

Feed it a git history (and optionally the pull requests that produced it), get back a
grouped, versioned, Keep-a-Changelog-style Markdown document. Designed to run inside CI
on release, with no interactive steps.

## Features

- Parses [Conventional Commits](https://www.conventionalcommits.org/) (`feat`, `fix`, `perf`, `BREAKING CHANGE`, scopes, footers)
- Enriches entries with GitHub pull request metadata (title, number, author, labels)
- Groups changes by type into configurable sections (Added / Fixed / Changed / Breaking ...)
- Infers the next semantic version bump from the change set
- Renders Markdown compatible with [Keep a Changelog](https://keepachangelog.com/)
- Pluggable: bring your own commit source, PR provider or renderer
- Zero runtime dependencies beyond the .NET BCL

## Quick start

```csharp
using DotnetChangelogGen;

var options = new ChangelogOptions
{
    RepositoryPath = ".",
    FromRef = "v1.2.0",
    ToRef = "HEAD",
    Version = "1.3.0",
    IncludeCommitLinks = true,
    RepositoryUrl = "https://github.com/acme/widgets",
};

IChangelogGenerator generator = new ChangelogGenerator(
    new GitCommitSource(),
    new ConventionalCommitParser(),
    new MarkdownChangelogRenderer());

string markdown = await generator.GenerateAsync(options);
Console.WriteLine(markdown);
```

Output:

```markdown
## [1.3.0] - 2026-09-24

### Added
- **api:** expose bulk export endpoint (#142) @vzaiets

### Fixed
- **auth:** refresh token race on concurrent requests (#139)
```

## Pull request enrichment

Pass a `GitHubPullRequestProvider` to the generator to attach PR number, title, author and labels to each entry:

```csharp
using DotnetChangelogGen;

var http = new HttpClient();
var prs = new GitHubPullRequestProvider(http, "acme", "widgets", Environment.GetEnvironmentVariable("GITHUB_TOKEN"));
var generator = new ChangelogGenerator(new GitCommitSource(), new ConventionalCommitParser(), new MarkdownChangelogRenderer(), prs);

string markdown = await generator.GenerateAsync(new ChangelogOptions
{
    FromRef = "v1.2.0",
    Version = "1.3.0",
    RepositoryUrl = new Uri("https://github.com/acme/widgets"),
});
```

The token is optional and is sent as a bearer credential when set:

- **Public repositories:** no token or scope is needed. Unauthenticated requests are limited to 60 per hour per IP, and the provider sends one request per commit, so a large release can exhaust this quickly.
- **Private repositories, or higher limits:** pass a token. A fine-grained token with `contents:read` on the repository is enough. Authenticated requests are limited to 5,000 per hour.
- **Rate limits:** when the limit is hit, GitHub responds with 403 or 429, and `GenerateAsync` throws an `HttpRequestException` carrying that status code. No partial changelog is returned. The provider runs at most 4 requests in parallel.

### Offline / custom sources

`InMemoryCommitSource` and `InMemoryPullRequestProvider` let you generate a changelog without touching git or GitHub, for tests or for repositories mirrored from another system. Refs are matched as SHA prefixes, so `FromRef` and `ToRef` must be SHAs rather than tag names:

```csharp
var commits = new InMemoryCommitSource(mirroredCommits);             // IEnumerable<RawCommit>
var prs = new InMemoryPullRequestProvider(mirroredPullRequests);     // SHA -> PullRequestInfo
var generator = new ChangelogGenerator(commits, new ConventionalCommitParser(), new MarkdownChangelogRenderer(), prs);
```

### Controlling the output

The following `ChangelogOptions` properties control what each bullet contains. All default to `true`:

- `IncludePullRequestLinks`: appends the PR reference, e.g. `(#142)`, linked when the PR has a URL.
- `IncludeAuthors`: appends the PR author as `@author`. Independent of the PR link toggle.
- `IncludeCommitLinks`: appends a short-SHA link to the commit. Requires `RepositoryUrl`; without it the link is omitted.
- `IncludeScope`: renders the conventional commit scope as a bold prefix, e.g. `**api:**`.

Sample bullet with all toggles at their defaults, then with each one turned off:

```markdown
# defaults
- **api:** expose bulk export endpoint ([#142](https://github.com/acme/widgets/pull/142)) @vzaiets ([3f2a9c1](https://github.com/acme/widgets/commit/3f2a9c1...))
# IncludePullRequestLinks = false
- **api:** expose bulk export endpoint @vzaiets ([3f2a9c1](https://github.com/acme/widgets/commit/3f2a9c1...))
# IncludeAuthors = false
- **api:** expose bulk export endpoint ([#142](https://github.com/acme/widgets/pull/142)) ([3f2a9c1](https://github.com/acme/widgets/commit/3f2a9c1...))
# IncludeCommitLinks = false
- **api:** expose bulk export endpoint ([#142](https://github.com/acme/widgets/pull/142)) @vzaiets
# IncludeScope = false
- expose bulk export endpoint ([#142](https://github.com/acme/widgets/pull/142)) @vzaiets ([3f2a9c1](https://github.com/acme/widgets/commit/3f2a9c1...))
```

## Installation

```bash
dotnet add package dotnet-changelog-gen
```

Or build from source:

```bash
git clone <repo-url>
cd dotnet-changelog-gen
dotnet build
dotnet test
```

Requires .NET 8.0 SDK or later.

## Status

Core pipeline implemented: parser, Markdown renderer, git CLI source, GitHub PR provider.

## License

MIT - see [LICENSE](LICENSE). Copyright 2026 Vladyslav Zaiets.
