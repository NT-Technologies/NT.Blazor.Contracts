# Test Project Guidelines

These instructions apply to work under `Tests/*`.

## Projects

A test's kind decides its project.

- **`NT.Blazor.Contracts.Tests`:** unit tests of the generator, the analyzers and the runtime library (`NT.Blazor.Contracts.Abstractions`).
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
- **`NT.Blazor.Contracts.PropertyTests`:** CsCheck property tests of both packages. See [Property Tests](#property-tests).
- **`NT.Blazor.Contracts.FuzzTests`:** SharpFuzz targets for the code in both packages that reads outside input. It's a console app, not an xUnit project, and runs on a schedule. See [Fuzz Tests](#fuzz-tests).

Every project under `Tests/` is listed in `NT.Blazor.Contracts.slnx` and sets `IsPackable` to `false`, because releases pack the whole solution. Every xUnit project also has a row in the `dotnet-test` matrix of `build-template.yml`, which is what makes CI run it.

## Frameworks & Libraries

- **Runner:** `xUnit.v3` on Microsoft Testing Platform (MTP), never VSTest. `global.json` makes `dotnet test` use MTP, and `UseMicrosoftTestingPlatformRunner` in `Directory.Build.props` makes a test executable use it when started directly. Don't add `Microsoft.NET.Test.Sdk` or `xunit.runner.visualstudio`: they're for VSTest.
- **Assertions:** `AwesomeAssertions`.
- **Test doubles:** prefer real objects and small hand-written stubs at boundaries (an `HttpMessageHandler`, an `AuthenticationStateProvider`). Add `NSubstitute` only when interaction verification is the behavior under test.
- **Test data:** `AutoFixture` for data the behavior under test doesn't depend on, such as the fields of a DTO that only has to arrive intact. Set the values the behavior needs explicitly in Arrange.
  - Generator inputs are C# source strings, and their exact shape is usually what the test is about: always write them out.
  - AutoFixture 4 can't create a `DateOnly`: register one (`fixture.Register(() => new DateOnly(2024, 6, 30))`).
  - AutoFixture gives one arbitrary value per run. When a rule must hold for every value, write a property test instead.
- **Property tests:** `CsCheck`, called inside ordinary xUnit tests.
- **Fuzz tests:** `SharpFuzz` with the libFuzzer engine.
- Neither package may reference a test package.

## Test Style & Quality

- Follow the Arrange, Act, Assert pattern with explicit comments.
- Each test asserts a single behavior or outcome. Use `[Theory]` for one rule over several inputs.
- Each test proves a stated claim about one piece of code, and fails when the code breaks that claim. A test that passes whatever the code does proves nothing: fix it or remove it. When in doubt, especially with generated inputs, break the code once and confirm the test fails.
- Each test reads on its own: it shows what is set up, what is called and what is checked. Repeated setup is fine.
  - Extract a helper only for machinery the test doesn't care about, such as compiling sources or starting a host. Pass in every value the test depends on, and keep the call under test and the assertions in the test.
  - A helper used by one class stays in that class's file. One shared across a project goes in `Infrastructure/`.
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

## Property & Fuzz Testing

Whenever you write tests, look for a property or a fuzz target to add:

- **A property test** where a rule holds over a range of inputs, not only for the examples: an invariant, a round trip, agreement with a simpler or authoritative reference, or "valid input succeeds, invalid input fails with the documented error".
- **A fuzz target** where our code parses or interprets text or bytes it didn't produce.

Skip both when no rule can be stated beyond the examples. A property that repeats the example tests with random values, or recomputes the result the way the implementation does, proves nothing more.

### Property Tests

The rules proved this way:

- **Client and endpoint agree** (`Binding/`): a value sent through a generated client reaches the endpoint unchanged, as a route value, query value, header, form field, file or stream. When a new type or place becomes bindable, add it to `Scalars` and `IBindings`.
- **Authorization** (`ContractAuthorizer/`): an in-process call is decided as ASP.NET Core's `AuthorizationMiddleware` decides a request.
- **API versions** (`ApiVersions/`): versions are accepted, rejected and ordered as Asp.Versioning does it.
- **Generation** (`ContractsGenerator/Generation`): a contract built from supported shapes gives code that compiles without a warning, and no diagnostics. When the generator learns a new shape, add it to `ContractSources`.
- **Unfinished code** (`ContractsGenerator/UnfinishedCode`): code that doesn't compile yet never makes the generator or an analyzer throw.
- **Caching** (`ContractsGenerator/Caching`): an edit that doesn't change a contract's meaning leaves the pipeline's steps cached.

How to write them:

- Build generators from `Gen` that produce only inputs satisfying the rule's preconditions. Don't filter heavily afterwards: CsCheck gives up before it reaches the failing case.
- Assert inside the `Sample` or `SampleAsync` callback, so a failure shrinks to a small input. The callback runs on several threads at once: share nothing mutable between samples.
- Use `SampleModelBased` for stateful code, against a small model in the test, and `SampleParallel` for thread safety.
- Generate C# source only when the claim is about the source. Otherwise compile the contract once, outside the callback, and generate the values sent through it: compiling is slow, and every assembly loaded stays loaded.
- Keep CsCheck's default iteration count (100), so the suite stays fast. While writing a property, soak it once with more: set the `CsCheck_Iter` environment variable, for example to `5000`.
- Break the code once and see the property fail. If it doesn't, the generator rarely makes the inputs that matter: use fewer, closer values, or start from a valid input and change one thing.
- State what the protocol or ASP.NET Core itself can't carry as a precondition, with a comment saying so.
- When CsCheck reports a failing seed, fix the bug and keep the case: an explicit example in `NT.Blazor.Contracts.Tests`, or the `seed:` argument with a comment naming the bug. A seed stops reproducing the case when the generator changes, so prefer the example.

### Fuzz Tests

Outside input here means:

| Input | Read by | What a target asserts |
| --- | --- | --- |
| Response status, headers and body, including error bodies and event streams | `ContractHttp`, `ContractException` | `SendAsync` returns a response, with any failure in `Error`; only the caller's own cancellation throws. Enumerating a stream yields items or throws `JsonException` |
| Route templates, API versions and header strings in attributes | `ContractsGenerator` | The generator doesn't throw, and what it generates has no syntax errors |
| A referenced project's XML documentation file | `ContractsGenerator` | As above; an unusable file leaves the endpoints undocumented |

Any other exception, a hang or a crash is a finding.

**Targets**

- Go through the public entry point, as the unit tests do. The generator's helpers are internal, and stay that way.
- Generator targets run through `Infrastructure/GeneratorTarget.cs`. The Roslyn driver catches a generator's exceptions and only reports `CS8785`, so it rethrows them, and it throws when generated code isn't valid C#.
- Put fuzzed attribute text into the source as an escaped literal (`SymbolDisplay.FormatLiteral`), so it reaches our parser instead of failing in the C# compiler.
- Fuzz our code, not the libraries it calls. Only `NT.Blazor.Contracts.dll` and `NT.Blazor.Contracts.Abstractions.dll` are instrumented; Roslyn, `System.Text.Json` and `System.Xml` aren't.

**Project**

- `Program.cs` maps each target name to its `ReadOnlySpanAction`. `Infrastructure/FuzzRunner.cs` runs the named one under libFuzzer. To reproduce a finding, pass its file: `dotnet run --project Tests/NT.Blazor.Contracts.FuzzTests -- api_version <file>`.
- `Corpus/` holds the seed inputs, taken from the unit tests' examples. `fuzz.dict` is a libFuzzer dictionary of the tokens our parsers look for (`{id:int}`, `:apiVersion}`, `<member name="M:`, `data:`), so mutated inputs get past the first check.

**Running**

- `Tests/fuzz.cs`, a file-based app, publishes and instruments the project, then fuzzes every target, each in its own libFuzzer process: `dotnet run Tests/fuzz.cs -- [--runs N | --seconds S] [--seed N] [--loop]`. Each target gets 100,000 inputs by default. It needs `sharpfuzz` and `libfuzzer-dotnet` on the `PATH`.
- An input that runs longer than 10 seconds is a hang, reported like a crash.
- The failing input, its seed and the log are kept in `artifacts/fuzz/`, or in `FUZZ_DIR` when it's set. Everything else is temporary, so each run starts from the seed corpus.
- `.github/workflows/fuzz.yml` runs it every night and on demand, never on pull requests. It pins the version of both tools and the checksum of the `libfuzzer-dotnet` download, and uploads the failing inputs.
- Every finding becomes a regression test in `NT.Blazor.Contracts.Tests` before its fix lands.

## File Organization

1. Create a folder for the production class (or, in the scenario project, the contract area) under test.
2. Create a separate test file for each method or behavior: `[MethodName].Tests.cs` for unit tests, and `[MethodName].IntegrationTests.cs` for tests whose subject is a whole app (the scenario project, the end-to-end and OpenAPI tests). A generator behavior's file stays `.Tests.cs` when some of its states compile and run the output or start a `TestHost`, so that all of them stay together (rule 3). Property tests end in `.PropertyTests.cs`, and fuzz targets in `.FuzzTests.cs`.
3. Keep all states of that method or behavior in its file.
4. Match each namespace to the project's root namespace plus the folder path. When a folder name matches a production type (for example `ContractHttp`), refer to the type through an alias or its full name.

## Coverage & Bug Reporting

- Cover the critical paths, edge cases and error handling. Each diagnostic (`NTBC0001`...) needs a test that proves it fires, and one that proves its fix works.
- Don't test a type that only holds data. Test the code that builds or reads it.
- Fuzz runs don't count towards coverage, so a fuzz target never replaces a unit test.
- Update tests whenever generator output, runtime behavior or documented behavior changes. Tests are part of the change.
- If a test exposes a bug, keep the failing test, and document the bug with a description and a potential fix.

## Validation

- Run focused filters while iterating: `dotnet test --project Tests/NT.Blazor.Contracts.Tests/NT.Blazor.Contracts.Tests.csproj --filter-class "*HighestTests"`. `--filter-method`, `--filter-namespace` and `--filter-trait` work the same way. MTP doesn't take VSTest's `--filter`, or a path without `--project` or `--solution`.
- Then run the whole solution, property tests included: `dotnet test --solution NT.Blazor.Contracts.slnx`.
- After adding or changing a fuzz target, or the parser it covers, run `Tests/fuzz.cs`. `dotnet test` doesn't run fuzz targets.
- Warnings are errors, and `dotnet format NT.Blazor.Contracts.slnx --verify-no-changes` must pass.
- If a validation command can't be run, say so in the final response.

## General Rules

- Never commit secrets or environment-specific configuration.
- Keep test sources free of names from the apps this library was extracted from. Use generic names (`Item`, `IMyRepository`).
