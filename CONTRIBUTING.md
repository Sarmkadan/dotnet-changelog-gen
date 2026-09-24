# Contributing

## Build

```bash
dotnet restore
dotnet build
```

Warnings are treated as errors. Fix them, do not suppress them without a comment explaining why.

## Test

```bash
dotnet test
```

Tests live in `tests/dotnet-changelog-gen.Tests` (xUnit). Every behavioural change needs a test.
Name tests `Method_Scenario_ExpectedResult`.

## Pull requests

1. Branch from `main`: `git checkout -b feat/short-description`.
2. Commit using [Conventional Commits](https://www.conventionalcommits.org/) - this project
   generates its own changelog from them:
   - `feat: ...` new functionality
   - `fix: ...` bug fix
   - `docs:`, `test:`, `refactor:`, `chore:` as appropriate
   - Append `BREAKING CHANGE: ...` in the footer for breaking API changes.
3. Keep PRs focused. One logical change per PR.
4. Make sure `dotnet build` and `dotnet test` pass locally before opening the PR.
5. Describe *why* in the PR body; the diff already shows *what*.

## Code style

Enforced by `.editorconfig`: 4-space indent, file-scoped namespaces, braces always,
`_camelCase` private fields, XML docs on all public members.
