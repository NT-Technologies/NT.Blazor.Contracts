# Contributing

## Building and testing

```
dotnet test
```

The repository builds with the .NET 10 SDK, which `global.json` pins. Warnings are errors, and `dotnet format NT.Blazor.Contracts.slnx --verify-no-changes` must pass. The rules for tests are in [Tests/AGENTS.md](Tests/AGENTS.md).

The tests cover ten things:
- **Generated source:** each generator's output compiles.
- **Decorator:** `[Authorize]`, `[AllowAnonymous]`, policies and `[ExcludeEndpoint]` behave as expected for direct calls.
- **Endpoints:** the generated endpoints run through a `TestServer` with real authentication, covering route, query, alias, `[NTQuery]` object, body and QUERY binding, plus 401/403 responses.
- **OpenAPI:** the OpenAPI document served by `Microsoft.AspNetCore.OpenApi` carries the XML docs. A second test compiles the contract into a separate library with its `.xml` file, the way a referenced Shared project arrives, and checks that the docs still reach the endpoints.
- **End to end:** generated clients call the generated endpoints in a `TestServer`: plain values, NTResult results and failures across HTTP, the decorator's failed results in-process, and API versions (the client sends the highest one each method supports, and conventions on `MapNTContracts` reach the versioned endpoints).
- **Analyzer:** a component shaped like Razor output, plus its `.razor.cs` part, with every guard form, each expected warning marked inline.
- **Undisposed responses:** each way a contract call's `HttpResponseMessage` can go undisposed (NTBC0017), including through methods, fields and lambdas, and each way of disposing it that clears the warning.
- **Scenarios (`Tests/NT.Blazor.Contracts.Scenarios`):** four contracts that gather the endpoint shapes a real app uses, each method called through its generated client against its generated endpoint: `IBindingScenarios` (routes, query values and objects, `BindAsync` types, headers, bodies, JSON Patch, HTTP QUERY, files with form and JSON fields), `IResponseScenarios` (text, nested and polymorphic JSON, null successes, pages, file downloads, failures, server-sent events), `IAccessScenarios` (stacked policies, roles, requirements the attribute carries, anonymous calls, in-process checks) and `IAttributeScenarios` (rate limits, feature gates and request size limits on the implementation). One test file per method.
- **Properties (`Tests/NT.Blazor.Contracts.PropertyTests`):** rules that hold for generated inputs: values of every type reach the endpoint unchanged, in-process authorization decides as ASP.NET Core's middleware does, API versions are read and ordered as Asp.Versioning does, contracts of any supported shape compile without a warning, unfinished code never makes the generator or analyzers throw, and comments regenerate nothing.
- **Fuzzing (`Tests/NT.Blazor.Contracts.FuzzTests`):** HTTP responses, route templates, API versions, fixed headers and XML documentation files, run nightly by `fuzz.yml`, or locally with `dotnet run Tests/fuzz.cs`.

## Trying a local build in an app

Reference the projects instead of the packages: Abstractions as a normal `ProjectReference` from `WebApp.Shared`, and the generator from `WebApp` and `WebApp.Client` as an analyzer:

```xml
<ProjectReference Include="..\NT.Blazor.Contracts\NT.Blazor.Contracts\NT.Blazor.Contracts.csproj" OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
```

For OpenAPI docs from `WebApp.Shared`, also import the package's targets into `WebApp`, which pass the Shared project's `.xml` file to the generator (`Microsoft.AspNetCore.OpenApi` 10 or later does this too):

```xml
<Import Project="..\NT.Blazor.Contracts\NT.Blazor.Contracts\build\NT.Blazor.Contracts.targets" />
```

Or pack both packages (`dotnet pack -c Release -o <folder>`) and add that folder as a package source.
