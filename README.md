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
- Zero runtime dependencies beyond the .NET BCL, except the `Microsoft.Extensions.*` abstractions (`DependencyInjection.Abstractions` and `Options`) that power the optional `AddChangelogGenerator` registration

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
- **Rate limits:** when the limit is hit, GitHub responds with 403 or 429, and `GenerateAsync` throws an `HttpRequestException` carrying that status code with a message that gives the reset time and suggests a token, while commits GitHub does not know (such as unpushed ones, HTTP 422) are skipped; no partial changelog is returned. The provider runs at most 4 requests in parallel.

### GitHub Enterprise Server

For GitHub Enterprise Server, set the client's base address to the API root, which includes the `/api/v3` path prefix:

```csharp
var http = new HttpClient { BaseAddress = new Uri("https://ghe.example.com/api/v3/") };
var prs = new GitHubPullRequestProvider(http, "acme", "widgets", Environment.GetEnvironmentVariable("GHE_TOKEN"));
```

A base address without the trailing slash is accepted too, and the provider adds it. The address must be absolute with an `http` or `https` scheme.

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

The scope and description are Markdown-escaped outside code spans, so characters such as `<`, `*`, `_`, `[` and `|` in commit subjects render as text.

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

## Running in CI

The generator is built to run unattended on a release. The sections below cover version inference, custom section titles, updating `CHANGELOG.md` in place, and a minimal GitHub Actions workflow.

### Version inference

When `ChangelogOptions.Version` is `null`, `ChangelogGenerator` calls `VersionBumpInferrer.InferNextVersion` to compute the next version from `FromRef` and the change set:

- any breaking change (a `!` after the type, or a `BREAKING CHANGE:` footer) bumps the major number
- `feat` bumps the minor number
- `fix`, `perf` or `revert` bumps the patch number
- on a `0.x.y` previous version, a breaking change bumps the minor number instead
- on a pre-release previous version, the next version is the stable release of the same line when the bump does not require moving past it (for example, `v1.3.0-rc.1` with `fix` gives `1.3.0`)
- when `FromRef` is `null` or not a semantic version tag, the version is `Unreleased` and the heading has no date

| Previous tag | Change set | Next version |
|---|---|---|
| `v1.2.0` | `fix` only | `1.2.1` |
| `v1.2.0` | `feat` and `fix` | `1.3.0` |
| `v1.2.0` | `feat!` or a `BREAKING CHANGE:` footer | `2.0.0` |
| `v0.4.0` | `feat!` or a `BREAKING CHANGE:` footer | `0.5.0` |
| `v1.3.0-rc.1` | `fix` only | `1.3.0` |
| `v2.0.0-beta.2` | `feat!` or a `BREAKING CHANGE:` footer | `2.0.0` |

The leading `v` is dropped from the result. If no commit in the range is a `feat`, `fix`, `perf`, `revert` or breaking change (for example, only `chore` or `docs` commits), the next version equals the previous one, so set `Version` explicitly for that release.

### Custom sections

`Sections` maps commit types to section titles and sets their display order. Types missing from the map are dropped unless `IncludeUnknownTypes` is on, in which case they are collected under `UnknownTypesSection` (default `Other`). Setting `BreakingChangesSection` to `null` keeps breaking commits in their type section instead of a separate `Breaking Changes` heading:

```csharp
var options = new ChangelogOptions
{
    FromRef = "v1.2.0",
    Version = "1.3.0",
    Sections = new Dictionary<string, string>
    {
        ["feat"] = "Features",
        ["fix"] = "Bug Fixes",
        ["perf"] = "Performance",
    },
    IncludeUnknownTypes = true,
    UnknownTypesSection = "Other",
    BreakingChangesSection = null, // inline breaking changes in their type section
};
```

With this mapping, `docs` and `chore` commits land under `Other`, and `revert` commits (which still bump the patch number) also land under `Other`.

### Updating CHANGELOG.md

Render the release with `GenerateAsync`, then pass the Markdown to `ChangelogFileUpdater`:

```csharp
string markdown = await generator.GenerateAsync(options);
await ChangelogFileUpdater.UpdateFileAsync("CHANGELOG.md", markdown);
```

The new release is inserted directly above the first `## ` heading, so it sits below the `# Changelog` title and newest releases stay on top. If the file already has a `## [<version>]` heading for the same version, that section is replaced instead of duplicated, so re-running a release is safe. A missing file is treated as empty.

### GitHub Actions example

The workflow below runs on version tags. `fetch-depth: 0` is mandatory: a default shallow checkout does not contain the tags, so `FromRef` cannot be resolved and the previous release cannot be found.

```yaml
name: Changelog

on:
  push:
    tags:
      - "v*"

permissions:
  contents: write

jobs:
  changelog:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
        with:
          fetch-depth: 0 # required so that the tags are visible

      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: 8.0.x

      - name: Generate CHANGELOG.md entry
        env:
          REF_NAME: ${{ github.ref_name }}
        run: |
          PREV_TAG=$(git describe --tags --abbrev=0 "${REF_NAME}^")
          # (planned) tools/release-notes is a placeholder console project that calls
          # ChangelogGenerator and ChangelogFileUpdater; the library itself ships no CLI.
          dotnet run --project tools/release-notes -- --from "$PREV_TAG" --version "${REF_NAME#v}"

      - name: Commit CHANGELOG.md
        run: |
          git config user.name "github-actions[bot]"
          git config user.email "41898282+github-actions[bot]@users.noreply.github.com"
          git add CHANGELOG.md
          git diff --cached --quiet && exit 0
          git commit -m "docs(changelog): release ${{ github.ref_name }}"
          git push origin HEAD:main # tag checkouts are detached, so push the branch explicitly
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
