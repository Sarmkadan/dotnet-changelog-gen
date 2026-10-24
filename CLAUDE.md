# dotnet-changelog-gen

Library that generates Markdown changelogs from conventional commits and GitHub PRs.
Target: net8.0. Root namespace: `DotnetChangelogGen`.

## Commands

```bash
dotnet build                                   # full solution, warnings are errors
dotnet test                                    # xUnit, tests/dotnet-changelog-gen.Tests
dotnet test --filter "FullyQualifiedName~Parser"  # subset
dotnet pack src/dotnet-changelog-gen -c Release   # NuGet package -> bin/Release/*.nupkg
```

## Layout

```
dotnet-changelog-gen.slnx
Directory.Build.props        # Nullable, LangVersion latest, TreatWarningsAsErrors, XML docs
src/dotnet-changelog-gen/    # the library (PackageId dotnet-changelog-gen)
tests/dotnet-changelog-gen.Tests/
```

## Architecture

Pipeline: **source -> parse -> enrich -> render**.

| Type | Role |
|---|---|
| `ICommitSource` | Yields raw commits for a ref range (git CLI, libgit2, GitHub API, fake for tests). |
| `IConventionalCommitParser` | Turns a raw commit message into a `ConventionalCommit` (type, scope, breaking, footers). |
| `IPullRequestProvider` | Optional. Resolves PR metadata (number, title, author, labels) for a commit SHA. |
| `IChangelogRenderer` | Renders a `ChangelogRelease` model into text (Markdown by default). |
| `IChangelogGenerator` | Orchestrates the above; the only thing consumers need to call. |
| `ChangelogGenerator` | Default implementation of `IChangelogGenerator`. |
| `ChangelogOptions` | All knobs: repo path, ref range, version, section mapping, link settings. |

Models (`ConventionalCommit`, `ChangelogEntry`, `ChangelogRelease`, `PullRequestInfo`) are
immutable records in `Models/`.

## Conventions

- File-scoped namespaces, braces always, 4 spaces (see `.editorconfig`).
- Every public member has XML docs; `GenerateDocumentationFile` is on and missing docs are errors.
- No external runtime dependencies in the library project, with one exception: the `Microsoft.Extensions.*` abstractions `Microsoft.Extensions.DependencyInjection.Abstractions` and `Microsoft.Extensions.Options` (8.0.x), used by `DependencyInjection/`. Nothing else may be added. Test project may use FluentAssertions/NSubstitute if added.
- Async APIs take a `CancellationToken` as the last parameter.
- Do not shell out to `gh`. GitHub access goes through `IPullRequestProvider` implementations only.
- Commit messages follow Conventional Commits (the tool dogfoods itself).
