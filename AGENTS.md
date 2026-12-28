# NT.Blazor.Contracts Guidelines

These instructions apply to the whole repository. Work under `Tests/*` also follows [Tests/AGENTS.md](Tests/AGENTS.md).

## Projects

- **`NT.Blazor.Contracts`:** the source generator and analyzers, shipped as one package.
  - It targets `netstandard2.0` and Roslyn 4.8. Use only APIs available there.
  - Don't raise `Microsoft.CodeAnalysis.CSharp`: the version is the oldest compiler the package supports, and Dependabot ignores it on purpose.
  - Layout:
    - `ContractsGenerator.cs` wires the incremental pipeline.
    - `Client/`, `Server/` and `Shared/` build and emit the code.
    - `Analyzers/` holds the analyzers.
    - `Diagnostics.cs` defines every diagnostic.
    - `StaticSources.cs` holds the source added to every compilation.
    - `build/NT.Blazor.Contracts.targets` is imported by consuming projects.
- **`NT.Blazor.Contracts.Abstractions`:** the `net10.0` runtime library that contracts reference and generated code calls.
- **Versioning:** both packages share one version (`Directory.Build.props`) and ship together. Change them together when generated code depends on new runtime APIs.

## Generator Rules

- **Pipeline models:** keep them equatable (records and `EquatableArray`) so incremental caching works. Never store symbols, syntax nodes or a `Compilation` in a model.
- **New diagnostics:** take the next free `NTBC` number. Add the diagnostic to `Diagnostics.cs` and to the Diagnostics table in [README.md](README.md). Test that it fires, and that its fix clears it.
- **Docs:** when what users write or get changes, update [README.md](README.md), and [RECIPES.md](RECIPES.md) when a recipe is affected.

## Build & Validation

- The .NET SDK is pinned in `global.json`, and warnings are errors.
- Before finishing, run:
  - `dotnet build NT.Blazor.Contracts.slnx`
  - `dotnet test --solution NT.Blazor.Contracts.slnx`
  - `dotnet format NT.Blazor.Contracts.slnx --verify-no-changes`
- CI fails below 90% coverage of both packages (`.github/workflows/build-template.yml`). Exclude code from coverage only where a test would prove nothing.
- To try a local build in an app, follow [CONTRIBUTING.md](CONTRIBUTING.md).

## Commits & Pull Requests

- Write commit messages as [Conventional Commits](https://www.conventionalcommits.org/) (`feat:`, `fix:`, `docs:`, `test:`, `refactor:`, `ci:`, `chore:`). semantic-release reads them to choose the next version and write the release notes:
  - `feat` releases a minor version.
  - `fix` releases a patch.
  - `!` or a `BREAKING CHANGE:` footer releases a major version.
- Branch from `main`, and open pull requests into `main`.

## General Rules

- Never commit secrets or environment-specific configuration.
- Keep code, docs and tests free of names from the apps this library was extracted from. Use generic names (`Item`, `IMyRepository`).

