# Test Project Guidelines

These instructions apply to work under `Tests/*`.

## Projects

- **`NT.Blazor.Contracts.Tests`:** the generator, the analyzer and the runtime library (`NT.Blazor.Contracts.Abstractions`).
  - Generator and analyzer tests compile test sources in memory through `Infrastructure/GeneratorHarness.cs`:
    - `Run` returns the generator diagnostics, generated sources and compilation errors. An overload adds references and additional files (a compiled Shared project and its XML docs).
    - `RunWithProperties` sets MSBuild properties the generator reads, such as `NTContractsGenerateClients`; `CompileAndLoadClientProject` compiles a contracts library and a client project that references it, and loads both.
    - `RunWithout` drops one framework assembly, such as `Asp.Versioning.Http`; `RunReplacing` swaps one for another of the same name.
    - `RunAfterEdit` runs the generator twice on one driver, so incremental caching can be checked.
    - `CompileAndLoad` compiles and loads the result; `InvokeStatic` calls into it.
    - `CompileLibrary` builds a referenced project the way MSBuild would: an assembly and its XML docs.
    - `AnalyzeAsync` runs the analyzer it's given (`UnguardedCallAnalyzer`, `UndisposedResponseAnalyzer`) over the generator's output.
  - The tests compile with the Roslyn version .NET 10 consumers build with, not the 4.8 the generator targets, so analyzers see the operation trees they'll see in real builds.
  - `Infrastructure/TestHost.cs` runs generated server code in a `TestServer`.
  - Runtime library tests call the helpers directly, with a stub `HttpMessageHandler` at the HTTP boundary.
- **`NT.Blazor.Contracts.Scenarios`:** integration tests. Generated clients call generated endpoints in a `TestServer` (`Infrastructure/ScenarioServer.cs`).
  - The contracts in `Contracts/` gather the endpoint shapes a real app uses.
  - Each contract method has its own test file.

## Frameworks & Libraries

- **Runner:** `xUnit.v3`.
- **Assertions:** `AwesomeAssertions`.
- **Test doubles:** prefer real objects and small hand-written stubs at boundaries (an `HttpMessageHandler`, an `AuthenticationStateProvider`). Add `NSubstitute` only when interaction verification is the behavior under test.
- **Test data:** use explicit values. Generator inputs are C# source strings, and their exact shape is usually what the test is about.

## Test Style & Quality

- Follow the Arrange, Act, Assert pattern with explicit comments.
- Each test asserts a single behavior or outcome. Use `[Theory]` for one rule over several inputs.
- Name test classes after the production method or behavior being tested.
- Name test methods with the pattern `[State]_[ExpectedBehavior]`, for example `RouteValueNotSimple_ReportsNTBC0004`.
- Verify behavior, not implementation details:
  - For generated code, prefer compiling and running it, or calling it over HTTP, to matching generated text.
  - Match generated text only when no observable behavior exists, such as endpoint metadata.
- Pass `TestContext.Current.CancellationToken` to APIs that accept a cancellation token (`xUnit1051` is an error).
- No sleeps, real network or real clock. Bound any wait with a cancellation token, so a regression fails instead of hanging.
- Every test must be independent: it must pass when run alone, in any order, and in parallel with the rest.
  - Arrange every prerequisite in the test or its constructor.
  - Shared fixtures (`ScenarioServer`) are read-only per test: give each test its own identifiers (for example `Log.NextId()`), and assert only on the data that test owns.
  - Restore any process-wide state you change (culture, environment variables, static state) in teardown or `finally`.
- Keep xUnit parallelization enabled. Don't use test ordering or blanket serialization to hide dependencies.

## File Organization

1. Create a folder for the production class (or, in the scenario project, the contract area) under test.
2. Create a separate test file for each method or behavior: `[MethodName].Tests.cs` for unit tests, and `[MethodName].IntegrationTests.cs` for tests whose subject is a whole app (the scenario project, the end-to-end and OpenAPI tests). A generator behavior's file stays `.Tests.cs` when some of its states compile and run the output or start a `TestHost`, so that all of them stay together (rule 3).
3. Keep all states of that method or behavior in its file.
4. Match each namespace to the project's root namespace plus the folder path. When a folder name matches a production type (for example `ContractHttp`), refer to the type through an alias or its full name.

## Coverage & Bug Reporting

- Cover the critical paths, edge cases and error handling. Each diagnostic (`NTBC0001`...) needs a test that proves it fires, and one that proves its fix works.
- Update tests whenever generator output, runtime behavior or documented behavior changes. Tests are part of the change.
- If a test exposes a bug, keep the failing test, and document the bug with a description and a potential fix.

## Validation

- Run focused filters while iterating, then the whole solution: `dotnet test NT.Blazor.Contracts.slnx`.
- Warnings are errors, and `dotnet format NT.Blazor.Contracts.slnx --verify-no-changes` must pass.
- If a validation command can't be run, say so in the final response.

## General Rules

- Never commit secrets or environment-specific configuration.
- Keep test sources free of names from the apps this library was extracted from. Use generic names (`Item`, `IMyRepository`).
