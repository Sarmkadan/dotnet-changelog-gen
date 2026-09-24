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

Early scaffold. Public API shape is defined; implementations are in progress.
See [CONTRIBUTING.md](CONTRIBUTING.md) to help.

## License

MIT - see [LICENSE](LICENSE). Copyright 2026 Vladyslav Zaiets.
