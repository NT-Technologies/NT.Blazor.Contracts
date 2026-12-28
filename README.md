# NT.Blazor.Contracts

A source generator for Blazor Interactive Auto apps that use a shared repository interface.

You write the shared interface, with route attributes (`[NTHttpGet]`, `[NTBody]`...), once. NT.Blazor.Contracts then generates:

- **Client (`WebApp.Client`):** an `HttpClient` implementation of every contract the project references, with requests built at compile time. To customise one method, declare a `[GenerateHttpClient]` partial class and write just that method.
- **Server (`WebApp`):** minimal API endpoints built from the same routes, forwarding to your service class.
- **Server (`WebApp`):** an authorization decorator. In-process calls (interactive server rendering and prerendering) get the same `[Authorize]` / `[AllowAnonymous]` checks as HTTP calls.

```
WebApp.Shared   IMyRepository           ← routes ([NTHttpGet]...) and authorization ([NTAuthorize]) live here
WebApp.Client   (generated)             ← nothing to write; a [GenerateHttpClient] partial class only to customise
WebApp          MyRepository            ← [GenerateEndpoints], plain service class, no attributes
```

## Quick start

Start from the Blazor Web App template with Interactive Auto rendering, and add a class library for the shared contract:

```
dotnet new blazor -n WebApp -int Auto
dotnet new classlib -n WebApp.Shared
dotnet add WebApp.Client reference WebApp.Shared
dotnet add WebApp.Shared package NT.Blazor.Contracts.Abstractions
dotnet add WebApp.Client package NT.Blazor.Contracts
dotnet add WebApp.Client package Microsoft.Extensions.Http
dotnet add WebApp package NT.Blazor.Contracts
```

`WebApp` already references `WebApp.Client`, so it gets the contract through it. `dotnet add` marks `NT.Blazor.Contracts` as `PrivateAssets="all"`, since it's a development dependency.

**1. The contract** (`WebApp.Shared`):

```csharp
using NT.Blazor.Contracts;

namespace WebApp.Shared;

public record TodoDto(int Id, string Title);

public interface ITodoRepository
{
    [NTHttpGet("/api/todos")]  Task<TodoDto[]> ListAsync(CancellationToken cancellationToken = default);
    [NTHttpPost("/api/todos")] Task<TodoDto> AddAsync([NTBody] TodoDto todo);
}
```

**2. The server** (`WebApp`): implement the contract as a plain service, then register and map it.

```csharp
using NT.Blazor.Contracts;
using WebApp.Shared;

namespace WebApp;

[GenerateEndpoints]
public class TodoRepository : ITodoRepository
{
    private static readonly List<TodoDto> _todos = [];

    public Task<TodoDto[]> ListAsync(CancellationToken cancellationToken)
    {
        lock (_todos) return Task.FromResult(_todos.ToArray());
    }

    public Task<TodoDto> AddAsync(TodoDto todo)
    {
        lock (_todos)
        {
            var added = todo with { Id = _todos.Count + 1 };
            _todos.Add(added);
            return Task.FromResult(added);
        }
    }
}
```

```csharp
// WebApp Program.cs
using NT.Blazor.Contracts;
using WebApp.Components;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();
builder.Services.AddNTContracts();          // TodoRepository, behind its authorization decorator

var app = builder.Build();
app.UseHttpsRedirection();
// With authentication, call UseAuthentication() and UseAuthorization() here, before UseAntiforgery()
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(WebApp.Client._Imports).Assembly);
app.MapNTContracts();                       // GET and POST /api/todos

app.Run();
```

**3. The client** (`WebApp.Client`): just the registration. The client for `ITodoRepository` is generated, because `WebApp.Client` is a Blazor WebAssembly project that references the contract (see [Client](#client)).

```csharp
// WebApp.Client Program.cs
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using NT.Blazor.Contracts;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.Services.AddNTContracts(options => options.BaseAddress = new Uri(builder.HostEnvironment.BaseAddress));

await builder.Build().RunAsync();
```

**4. A page** (`WebApp.Client/Pages/Todos.razor`): inject the contract. Prerendered and on the server it calls `TodoRepository` in-process; in WebAssembly it calls the endpoints over HTTP.

```razor
@page "/todos"
@rendermode InteractiveAuto
@using WebApp.Shared
@inject ITodoRepository Repository

<ul>
    @foreach (var todo in _todos)
    {
        <li>@todo.Title</li>
    }
</ul>

<input @bind="_title" />
<button @onclick="AddAsync">Add</button>

@code {
    private TodoDto[] _todos = [];
    private string _title = "";

    protected override async Task OnInitializedAsync() => _todos = await Repository.ListAsync();

    private async Task AddAsync()
    {
        await Repository.AddAsync(new TodoDto(0, _title));
        _todos = await Repository.ListAsync();
    }
}
```

Next: require sign-in or a policy with `[NTAuthorize]` on the interface (see [Shared](#shared) and [How authorization works](#how-authorization-works)), and hide what a user can't do with [permission checks](#permission-checks). For uploads, downloads, progress, results and more, see the [recipes](https://github.com/NT-Technologies/NT.Blazor.Contracts/blob/HEAD/RECIPES.md).

## Setup

Requires .NET 10 (C# 12 or later). There are two packages:

| Package | Reference from | Holds |
|---|---|---|
| `NT.Blazor.Contracts.Abstractions` | `WebApp.Shared` (flows to `WebApp` and `WebApp.Client` through it) | The route and versioning attributes, `[NTAuthorize]`, the response types, and the HTTP and authorization helpers the generated code calls |
| `NT.Blazor.Contracts` | **both** `WebApp` and `WebApp.Client` (not Shared) | The generator and analyzers; a development dependency, so it doesn't flow on |

```xml
<!-- WebApp.Shared -->
<PackageReference Include="NT.Blazor.Contracts.Abstractions" Version="1.0.0" />
<!-- WebApp and WebApp.Client -->
<PackageReference Include="NT.Blazor.Contracts" Version="1.0.0" PrivateAssets="all" />
```

Use the same version of both packages, for example through one `Version` property or Central Package Management: the generated code calls Abstractions as of its own version, so the generator reports error **NTBC0018** when it finds another.

Other packages, only when you use them: `Microsoft.Extensions.Http` in `WebApp.Client` (for `AddNTContracts`), `Asp.Versioning.Http` in `WebApp` for versioned contracts (see [API versioning](#api-versioning)), and `Microsoft.Extensions.Http.Resilience` for `AddStandardResilienceHandler`. There's no Refit dependency.

For OpenAPI docs (see [OpenAPI](#openapi)), `WebApp.Shared` also needs `<GenerateDocumentationFile>true</GenerateDocumentationFile>`. The package passes that `.xml` file to the generator in `WebApp`; nothing else is needed.

## Shared

```csharp
using Microsoft.AspNetCore.Authorization;   // [AllowAnonymous]
using NT.Blazor.Contracts;

// MyDto and Search are your own classes
[NTAuthorize]
public interface IMyRepository
{
    [NTHttpGet("/api/my/{id}"), AllowAnonymous]             Task<MyDto> GetAsync(int id, CancellationToken cancellationToken = default);
    [NTHttpGet("/api/my")]                                  Task<MyDto[]> SearchAsync([NTQuery] Search search);
    [NTHttpGet("/api/my/count")]                            Task<int> CountAsync([NTAliasAs("q")] string? filter);
    [NTHttpPost("/api/my"), NTAuthorize(Policy = "Admin")]  Task<MyDto> SaveAsync([NTBody] MyDto dto);
    [NTHttpDelete("/api/my/{id}")]                          Task DeleteAsync(int id);
    [NTHttpQuery("/api/my/find")]                           Task<MyDto[]> FindAsync(Search search);   // HTTP QUERY: input in the body
}
```

**Authorization lives on the interface.** Interface-level attributes apply to every method, then method-level attributes are added, the same way controller and action attributes combine in MVC. Only the contract interface's own type-level attributes count, not those on interfaces it inherits from.

Use `[NTAuthorize]` (namespace `NT.Blazor.Contracts`) rather than ASP.NET's `[Authorize]`:
- ASP.NET's `[Authorize]` can only be applied to classes and methods, not interfaces. `NTAuthorizeAttribute` is a subclass that also allows interfaces, with the same `Policy`, `Roles` and `AuthenticationSchemes` properties.
- Its own name can't clash with other libraries' `[Authorize]` attributes.

`[AllowAnonymous]` is ASP.NET's own. Any attribute implementing `IAuthorizeData` or `IAllowAnonymous` works; the generator rebuilds it as source, so it must be `public` with a public constructor.

Routes come from `[NTHttpGet]`, `[NTHttpPost]`, `[NTHttpPut]`, `[NTHttpPatch]`, `[NTHttpDelete]`, `[NTHttpHead]`, `[NTHttpOptions]` and `[NTHttpQuery]`. Parameters use `[NTBody]`, `[NTQuery]`, `[NTHeader("X-Name")]` and `[NTAliasAs("name")]`, and `[NTHeaders("Name: value")]` adds fixed headers to an interface or method. See [Parameter binding](#parameter-binding).

> Coming from Refit: the attributes map one to one (`[Get]` → `[NTHttpGet]`, `[Body]` → `[NTBody]`, `[Query]` → `[NTQuery]`, `[Header]` → `[NTHeader]`, `[Headers]` → `[NTHeaders]`, `[AliasAs]` → `[NTAliasAs]`). Put them on the shared repository interface; both generators read the routes from there.

## Client

A Blazor WebAssembly project (`Microsoft.NET.Sdk.BlazorWebAssembly`, like the template's `WebApp.Client`) gets a client for every contract it references: each public interface with route attributes in a referenced project, other than a base interface of another contract. There's nothing to declare. The server project uses the Web SDK, so it gets none and keeps calling your service in-process.

To turn this on or off yourself, for example in a Blazor Hybrid app, set the MSBuild property in the project:

```xml
<PropertyGroup>
  <NTContractsGenerateClients>true</NTContractsGenerateClients>   <!-- or false -->
</PropertyGroup>
```

The generated clients are internal classes named after the contract (`ITodoRepository` → `TodoRepositoryClient`). A contract declared in the client project itself gets none; declare a class for it, as below.

To customise a contract's client, declare a `[GenerateHttpClient]` partial class that implements it. It replaces the generated one, and you write only the methods that need custom logic:

```csharp
using NT.Blazor.Contracts;   // [GenerateHttpClient], ContractResponses

[GenerateHttpClient]
public partial class MyRepository : IMyRepository
{
    // Only the methods that need custom logic. Everything else is generated.
    public Task<MyDto> SaveAsync(MyDto dto)
    {
        // validate, cache, retry... then:
        return ContractResponses.ContentAsync(_api.SaveAsync(dto));
    }
}
```

```csharp
// WebApp.Client Program.cs  (needs the Microsoft.Extensions.Http package)
using NT.Blazor.Contracts;

builder.Services.AddNTContracts(options =>
{
    options.BaseAddress = new Uri(builder.HostEnvironment.BaseAddress);
    options.ConfigureHttpClient = client => client.AddStandardResilienceHandler();   // optional: an IHttpClientBuilder, once per client
});
```

`AddNTContracts` registers every client in the project, generated or `[GenerateHttpClient]`, as the typed `HttpClient` for its contract. Remove any existing `AddHttpClient<IMyRepository, MyRepository>()` or Refit `AddRefitClient<IMyRepository>()` registrations, because they would register the same interface.

What gets generated:

| Generated member | Notes |
|---|---|
| `_api` | The contract's routes over HTTP, returning `Task<IContractResponse<MyDto>>` for `Task<MyDto>` and `Task<IContractResponse>` for `Task`. Use it in your custom methods, and convert with `ContractResponses` or your own converter. An async contract method gets an async transport method. |
| Constructor `(HttpClient)` | Only generated if you declare no constructor. A primary constructor needs an `HttpClient` parameter, which `_api` is built from (**NTBC0015** otherwise), e.g. `partial class MyRepository(HttpClient http, ILogger<MyRepository> log)`. In a constructor you write, assign `_api = CreateApi(httpClient);`. |
| Reserved names | The client's own members are `_api`, `Transport`, `CreateApi`, `CreateJsonOptions` and `ConfigureJson`, so don't give a contract method one of these names. |
| `ConfigureJson` | Optional partial hook for the JSON options, which start from the web defaults: `static partial void ConfigureJson(JsonSerializerOptions o) => o.TypeInfoResolverChain.Insert(0, MyJsonContext.Default);`. The endpoints use the server's `JsonOptions` (`ConfigureHttpJsonOptions`), so apply custom settings, such as enums as strings or extra converters, on both sides. A trimmed app with reflection-based JSON turned off must set a source-generated context here. |
| Forwarding methods | One per contract method you didn't implement. Each converts `_api`'s response to the contract's return type: with a [registered converter](#results-and-converters) if one matches, otherwise with `ContractResponses`. A method that can't be sent over HTTP throws `NotSupportedException` (warning **NTBC0004**, with the reason). |
| `ContractResponses` (Abstractions) | `ContentAsync(response)` returns the content (`default`, such as `null`, for a `204 No Content`) and `EnsureSuccessAsync(response)` just checks success. Both throw `UnauthorizedAccessException` for `401`/`403`, the same exception the server decorator throws, so components can catch one exception type for both render modes. Other failures throw the response's `Error`: a `ContractException` (status code, body) or the `HttpRequestException` when no response arrived. |

Methods that return `IContractResponse`, `IContractResponse<T>` or `HttpResponseMessage` get the response itself. An `HttpResponseMessage` is returned once its headers arrive, with the body still streaming over the connection, so dispose it when you're done:

```csharp
[NTHttpGet("/api/reports/{id}/file")] Task<HttpResponseMessage> DownloadAsync(int id);

using var response = await Reports.DownloadAsync(id);
await using var file = await response.Content.ReadAsStreamAsync();
```

Warning **NTBC0017** reports a response that's never disposed. It follows the response wherever it goes until it finds a `using` or a `Dispose()`:

- Locals, `await`, `.Result`, arrays, lists and `foreach`. A call that's never awaited is flagged too, and disposing the task doesn't dispose the response.
- Methods it's passed to, and back out of them when they return it. A method in another project, such as `Console.WriteLine(response)`, doesn't count, unless it returns the response, like `Task.WhenAll`.
- Fields and properties: the class that holds it has to dispose it.
- Returns: a method that returns the response is checked where it's called. A lambda whose delegate drops it, such as `() => Reports.DownloadAsync(id)` as an event handler, is flagged.

A `Dispose()` inside an `if` counts for every path. When you dispose a response somewhere the analyzer can't see, suppress the warning at that call.

How requests are sent (`ContractHttp` in Abstractions):
- Values go into the route, query string and form fields with the invariant culture and round-trip dates (ISO `yyyy-MM-dd` for `DateOnly`), the way the endpoints parse them. Collections repeat the key (`ids=1&ids=2`); a `KeyValuePair` goes as `key,value`.
- A header value with a line break or a null character throws `ArgumentException` before sending, because a line break would add headers of its own to the request.
- A fixed `[NTHeaders("Content-Type: ...")]` replaces the JSON default on the body (e.g. `application/json-patch+json`).
- Bodies are JSON. `string` results are read as text and `Stream` results as the response stream, handed over as it arrives (dispose it when done); everything else is JSON.
- Failures don't throw from `_api`: an unsuccessful status gives a `ContractException` in `Error`, and a failed connection or `HttpClient` timeout gives the `HttpRequestException` (with no `Response`). A successful body that can't be read gives its exception in `Error` too: a `JsonException`, or an `InvalidOperationException` for a charset .NET doesn't know (`utf8` without the hyphen, `windows-1252`). An unsuccessful one in such a charset is read as UTF-8, so `ContractException.Content` still has it. Cancelling your own token still throws.
- Each request carries its contract type and method name in `HttpRequestMessage.Options` (`ContractHttp.ContractKey`, `ContractHttp.MethodKey`) for message handlers. Add authorization headers and other request changes with handlers (`ConfigureHttpClient`).

## Server

```csharp
using NT.Blazor.Contracts;   // [GenerateEndpoints], [ExcludeEndpoint]

[GenerateEndpoints]
public class MyRepository(AppDbContext db) : IMyRepository
{
    public Task<MyDto> GetAsync(int id, CancellationToken cancellationToken) => ...;

    public Task<MyDto> SaveAsync(MyDto dto) => ...;

    [ExcludeEndpoint]               // no HTTP endpoint; still authorization-checked in-process
    public Task DeleteAsync(int id) => ...;
    ...
}
```

```csharp
// WebApp Program.cs
using NT.Blazor.Contracts;

builder.Services.AddNTContracts();   // every [GenerateEndpoints] class; replaces AddScoped<IMyRepository, MyRepository>()

app.MapNTContracts();                // every endpoint; conventions you chain (e.g. .RequireAuthorization()) apply to all of them
```

Both methods cover every `[GenerateEndpoints]` class in the project. They need two calls because services are registered before `builder.Build()`, and endpoints can only be mapped on the built `app`.

The class is a plain service now: the contract's routes replace `[ApiController]`, `[Route]` and `[HttpGet]`, which are ignored if left on it, and its other endpoint attributes carry over (see [Endpoint attributes](#endpoint-attributes)). `[Authorize]`/`[AllowAnonymous]` left on the class or its methods are ignored and reported as warning **NTBC0008**. A contract method without an HTTP attribute gets warning **NTBC0005**; mark the implementation `[ExcludeEndpoint]` when that's intended.

`MapNTContracts` returns an `IEndpointConventionBuilder`. Versioned contracts (see [API versioning](#api-versioning)) are mapped as their own Asp.Versioning APIs, which can't be nested in a route group, so the result passes each convention to every group.

### Antiforgery

A plain HTML form on another site can send two kinds of request with the user's cookies and no CORS preflight: a form post, and a POST with no body. So generated endpoints of those two kinds check an antiforgery token:

- **Which endpoints:** file uploads (see [Files](#files)) and POSTs with no body. JSON requests need no token, because another site can't send `application/json` (or PUT, PATCH, DELETE or QUERY) without a CORS preflight.
- **When:** in apps that call `UseAntiforgery()`, which every Blazor Web App does. A request without a token gets a `400` problem response.
- **Blazor clients send it for you:** client-side `AddNTContracts` adds a generated `ContractAntiforgeryHandler`, which sends the token the server rendered into the page: as a form field in uploads, and in the `RequestVerificationToken` header on a POST with no body. Keep `AntiforgeryOptions.HeaderName` at its default.
- **Other callers** (scripts, mobile apps, services with bearer tokens) have no token. Turn the check off for every generated endpoint with `app.MapNTContracts().DisableAntiforgery()`, or for one endpoint with `[RequireAntiforgeryToken(false)]` on its implementation method. MVC's `[IgnoreAntiforgeryToken]` doesn't apply to endpoints (warning **NTBC0016**).
- **Without antiforgery services**, such as a standalone WebAssembly app's API server, nothing is checked. With the services but no `UseAntiforgery()`, these requests fail, as ASP.NET does for any form endpoint.

### Endpoint attributes

Attributes on the `[GenerateEndpoints]` class and its methods apply to the generated endpoints, as they would to a controller's actions. The class's apply to every endpoint, and a method's override its class's:

```csharp
[GenerateEndpoints, Tags("Reports"), ResponseCache(Duration = 60)]
public class ReportService : IReportService {
    [EnableRateLimiting("per-user"), FeatureGate("Exports"), RequestSizeLimit(1_000_000), EndpointSummary("Exports a report")]
    public Task<ReportDto> ExportAsync(ReportRequest request, CancellationToken cancellationToken = default) { ... }
}
```

- Endpoint metadata (`[EnableRateLimiting]`, `[DisableRateLimiting]`, `[RequestSizeLimit]`, `[OutputCache]`, `[Tags]`, `[EndpointSummary]`, `[EndpointDescription]`, `[ProducesResponseType]`, your own metadata attributes ...) is added to the endpoint as is, so the middleware that reads it (`UseRateLimiter()`, `UseOutputCache()`, OpenAPI) works as it does for any minimal API.
- `[Tags]` replaces the default tag, the class name.
- `[EndpointName]` on a method replaces the endpoint's name (see [Endpoint names](#endpoint-names)).
- Two MVC filters are translated: `[FeatureGate]` (`Microsoft.FeatureManagement.AspNetCore` 4 or later) becomes `WithFeatureGate`, so a disabled feature answers `404`; `[ResponseCache]` sets the `Cache-Control`, `Pragma` and `Vary` headers as MVC does, including a `CacheProfileName` from `MvcOptions` (`VaryByQueryKeys` needs `UseResponseCaching()`). Two things differ from MVC. A response to a signed-in user is `private` where MVC would make it `public`, so a CDN or proxy never serves one user's data to another. And the profile is read in `MapNTContracts`, so an unknown `CacheProfileName`, or a profile without a `Duration` (and not `NoStore`), fails at startup.
- Other MVC filters (`[ServiceFilter]`, `[TypeFilter]`, `ActionFilterAttribute` subclasses ...) only run in the MVC pipeline, so they're ignored with warning **NTBC0016**. Rewrite them as an endpoint filter and add it with `app.MapNTContracts().AddEndpointFilter(...)`, or as a metadata attribute that middleware reads.
- Authorization attributes are the exception: they belong on the interface (**NTBC0008**, see [How authorization works](#how-authorization-works)).

### Endpoint names

Each endpoint gets a name (`WithName`, which is also its OpenAPI `operationId`):
- `[EndpointName("...")]` on the implementation method, if present.
- Otherwise `[DisplayName("...")]` (from `System.ComponentModel`) on the interface method, if present.
- Otherwise the method name without `Async`, split into words: `GetByEmailAsync` → `Get By Email`, `ExportHTMLReportAsync` → `Export HTML Report`.

Names must be unique across the app. Two methods with the same name (e.g. `GetAsync` on two contracts) fail the build with **NTBC0007**; give one of them a `[DisplayName]` or an `[EndpointName]`.

### OpenAPI

Endpoint docs come from the XML doc comments on the **interface**, so they cost nothing in WebAssembly (doc comments compile to a separate `.xml` file that isn't shipped):

```csharp
/// <summary>Gets one item.</summary>
/// <remarks>Includes archived items.</remarks>
/// <param name="id">The item id.</param>
/// <returns>The item.</returns>
/// <response code="404">No item with that id.</response>
[NTHttpGet("/api/my/{id}"), AllowAnonymous]
Task<MyDto> GetAsync(int id, CancellationToken cancellationToken = default);
```

| Doc comment | OpenAPI |
|---|---|
| `<summary>` | Operation summary (`WithSummary`) |
| `<remarks>` | Operation description (`WithDescription`) |
| `<param name="x">` | Parameter description, or the request body's for a body parameter, through `[Description]` on the endpoint's parameter. It follows `[NTAliasAs]`, so a `filter` documented as `<param name="filter">` describes the `q` query parameter. |
| `<returns>` | Description of the `200` response |
| `<response code="404">` | A documented response. `2xx` responses use the method's return type (`204` has no body). Others use `ProblemDetails` (`application/problem+json`). |

References in the text (`<see cref="MyDto"/>`, `<paramref>`, `<c>`) become plain names, and `<para>` becomes a blank line. The tag is the class name (`WithTags`) unless the class or method has `[Tags]`, and the `operationId` is the endpoint name (see [Endpoint names](#endpoint-names)).

The documented responses come from metadata the generator adds, not from the code. If you document `201` but the endpoint actually returns `200`, the OpenAPI document says both. Parameters of an `[NTQuery]` object aren't described yet. QUERY endpoints don't appear in the document: ASP.NET writes OpenAPI 3.1, which has no QUERY operation (OpenAPI 3.2 adds one).

### How authorization works

| Path | Who enforces it |
|---|---|
| HTTP endpoint (WASM / client-side) | The interface and method attributes are added as endpoint metadata, so the normal `UseAuthorization()` middleware applies them, exactly as with controllers. |
| `IMyRepository` injected on the server (interactive server rendering, prerendering) | `AddNTContracts()` binds `IMyRepository` to the generated `MyRepositoryAuthorizationDecorator`. It passes the same generated attribute instances to `IContractAuthorizer<IMyRepository>` (from the Abstractions package), which checks them with `IAuthorizationService` against the caller before your class is called: `AuthenticationStateProvider`'s user, or the request's user when one contract calls another during an HTTP request (see [The current caller](#the-current-caller)). The server needs an `AuthenticationStateProvider`, which `AddRazorComponents()` registers. Requirements an attribute carries itself (`IAuthorizationRequirementData`) count too, as they do for the endpoint. |

The decorator follows the middleware's rules:
- Any `[AllowAnonymous]` skips authorization.
- Otherwise the interface-level and method-level `[Authorize]` attributes are combined with `AuthorizationPolicy.CombineAsync`, the same method ASP.NET itself uses.
- With no attributes at all, the fallback policy applies, if you've configured one.
- A failed check throws `UnauthorizedAccessException`.

Endpoints resolve the concrete `MyRepository`, not the decorator, so HTTP calls aren't checked twice.

Some things are **not** mirrored on the in-process path:
- **`AuthenticationSchemes` on `[Authorize]`:** the decorator always uses the caller's user, from the circuit or the request.
- **Conventions added to the route group** (e.g. `MapNTContracts().RequireAuthorization()`): the decorator can't see these. Put authorization on the interface or its methods instead.
- **Resource-based checks** ("does this user own this record?"): attributes can't see the record. Inject `IAuthorizationService` and [`IContractUser`](#the-current-caller), and check inside the method. See [Check who owns a record](https://github.com/NT-Technologies/NT.Blazor.Contracts/blob/HEAD/RECIPES.md#check-who-owns-a-record).

### The current caller

Inject `IContractUser` (from the Abstractions package) into a `[GenerateEndpoints]` class to scope data to the caller once authorization has let the call through. `AddNTContracts()` registers it, and the generated code sets its `User` on every path, so you don't need `IHttpContextAccessor`, a `CircuitHandler` or middleware of your own:

| Path | Who sets `User` |
|---|---|
| HTTP endpoint | The endpoint, from `HttpContext.User`, before your class is called. |
| `IMyRepository` injected on the server (prerendering, interactive server rendering) | The decorator, from `AuthenticationStateProvider`, on every call, `[AllowAnonymous]` methods included. In a circuit, each call sees the user's current authentication state. |
| One contract calling another during an HTTP request | Nobody: the endpoint already set it. The inner decorator checks its rules against the request's user, and doesn't call `AuthenticationStateProvider`, which throws outside a Blazor render. |
| `IMyRepository` called from other code during an HTTP request (a controller, your own endpoint) | Nobody by default: the class sees an anonymous user, and methods that need a signed-in user are denied. Call `app.UseNTContractUser()` after `UseAuthentication()` to set it from the request. |

```csharp
[GenerateEndpoints]
public class ItemRepository(AppDbContext db, IContractUser caller) : IItemRepository
{
    public Task<List<ItemDto>> GetMineAsync()
    {
        var userId = caller.User.FindFirstValue(ClaimTypes.NameIdentifier);
        return db.Items.Where(i => i.OwnerId == userId).Select(i => new ItemDto(i.Id, i.Name)).ToListAsync();
    }
}
```

Read `User` inside each method, not in the constructor: it's set just before each call, after the class is created. Until then, and in a class resolved without going through an endpoint or the decorator, it's an anonymous user, never null.

### Permission checks

For every contract method that requires authorization (an `[NTAuthorize]` applies and no `[AllowAnonymous]`), the generator adds an async check you can call before showing or calling something:

```razor
@inject IMyRepository Repository
@inject IContractAuthorizer<IMyRepository> Permissions

@if (_canSave)
{
    <button @onclick="SaveAsync">Save</button>
}

@code {
    private bool _canSave;

    protected override async Task OnInitializedAsync() => _canSave = await Permissions.CanSaveAsync();
}
```

- The checks are extension methods on `IContractAuthorizer<TContract>`, generated in a `{Contract}Permissions` class (e.g. `MyRepositoryPermissions`) in the **contract's namespace**, so the `@using` that brings in `IMyRepository` brings them in too. Being keyed by the contract, `CanSaveAsync` on two contracts never clash.
- They use the same rules as the endpoints and the decorator. A component gets the same answer when it's prerendered, running on the server, or running in WebAssembly.
- Both `AddNTContracts` calls (server and client) register `IContractAuthorizer<>`. In WebAssembly it needs authorization services and the user's claims:
  - Call `AddAuthorizationCore()` and register the same policies as the server (define them once in Shared).
  - Send the claims the policies need to the browser: `AddAuthenticationStateSerialization(o => o.SerializeAllClaims = true)` on the server, `AddAuthenticationStateDeserialization()` on the client.
- A check is a UI hint. The server still enforces the rules on every call.
- Overloads share one check when their rules match. When they differ, no check is generated and **NTBC0009** asks you to rename them.

### Unguarded calls (NTBC0010)

The package also ships an analyzer. In components, it warns when a call to a method that requires authorization isn't guarded, so a user who lacks access never sees a button that can only fail. The warning points at the `.razor` line, or the `.razor.cs` line when the call is there. A call counts as guarded when:

- It's inside the `Authorized` (or default) content of an `<AuthorizeView>` whose `Policy`/`Roles` cover the method.
- It's under a true `CanXAsync()` result: `if (await Permissions.CanSaveAsync())`, `if (!await Permissions.CanSaveAsync()) return;`, or the right side of `&&`.
- The condition is a field, property or local that only ever holds that result (or `false`), like `_canSave` above. It may be set in `.razor.cs` and tested with `@if` in markup.
- The condition is a method of the component that only returns such a result (a guard helper in `.razor.cs`).
- It's in a method of the component, and every place the component references that method is guarded. For example, `SaveAsync` in `.razor.cs` is guarded when its only `@onclick` sits inside `@if (_canSave)`. If one reference isn't guarded, the call inside `SaveAsync` is flagged, and you fix it by guarding that reference.
- It's inside `try { } catch (UnauthorizedAccessException) { }` (or a base exception type, without a filter).
- The component has `@attribute [Authorize]` that covers the method.

"Covers" means the same thing for `<AuthorizeView>` and pages. A method that only needs a signed-in user is covered by any rule. A method with a policy or roles needs that exact policy or those exact roles.

The analyzer only follows guards within the component. A call made through another service, or a policy that's only known at runtime (`Policy="@policy"`), counts as unguarded. If that guard is intentional, suppress the warning with `#pragma warning disable NTBC0010` or in `.editorconfig`.

### Parameter binding

The generator reads the parameter attributes and picks the matching minimal API binding:

| Contract | Endpoint |
|---|---|
| `{id}` in route (or `[NTAliasAs]` matching it) | `[FromRoute(Name = "id")]` |
| `[NTBody]` | `[FromBody]` |
| `[NTHeader("X-Foo")]` | `[FromHeader(Name = "X-Foo")]` |
| Simple type, or an array, `IEnumerable<T>`, `List<T>`, `HashSet<T>` etc. of them, not in the route | `[FromQuery(Name = alias ?? name)]` (collections bind as an array and are copied into `List`/`HashSet` types); beside a file, `[FromForm(Name = ...)]` instead, unless it has `[NTQuery]` |
| Complex type with a static `BindAsync(HttpContext)` | the type itself (it binds itself) |
| Other complex type: `[NTQuery]`, any verb but POST/PUT/PATCH/QUERY, or one of several unattributed complex parameters | `[AsParameters]` (properties bound from the query string) |
| Single unattributed complex type on POST/PUT/PATCH/QUERY | `[FromBody]` (the implicit body) |
| `CancellationToken` | `HttpContext.RequestAborted` |
| `Stream` with `[NTFile]`, or a collection of them (POST/PUT/PATCH) | `[FromForm(Name = ...)] IFormFile`, passed on as `OpenReadStream()`; collections are read from `IFormFileCollection` by name |
| The parameters `[NTFile]` names | the upload's `ContentType` and `FileName` |
| Other complex type beside a file (or `[NTBody]` there) | `[FromForm(Name = ...)] string`, deserialized as JSON with the app's `JsonOptions` |

The client sends parameters by the same rules, so the two always agree. An `[NTQuery]` object's public settable (or `init`) properties are sent under their own names, which is what `[AsParameters]` binds; computed get-only properties are left out. For a `BindAsync` type the client also sends collections and key/value pairs, so its `BindAsync` should read repeated keys. A collection left out of the request arrives empty, not null (as with MVC).

Unsupported cases get warning **NTBC0005** and no endpoint on the server, and **NTBC0004** on the client, rather than a broken one:
- No HTTP attribute (on the server, mark the implementation `[ExcludeEndpoint]` if that's intended)
- Generic methods
- Route or header parameters that aren't simple values, and more than one `[NTBody]` parameter
- Query collections whose items aren't simple values
- Query strings in the route template
- `{obj.Prop}` placeholders
- Optional route values (`{id?}`, `{id:int?}`, `{v:apiVersion?}`): declare a second route without the segment instead
- Query objects with properties that aren't simple values or arrays of them, unless the type has `BindAsync` (minimal APIs' `[AsParameters]` binds only arrays, so make the property an array or add `BindAsync`)
- `Stream` parameters on verbs other than POST, PUT and PATCH, without `[NTFile(ContentType = ...)]`, or whose `[NTFile]` names don't match (see [Files](#files))
- A `Stream` inside a DTO: implement that method yourself (client: write it in a `[GenerateHttpClient]` partial class; server: `[ExcludeEndpoint]` and map the endpoint by hand)
- Client only: route placeholders without a matching parameter, catch-all (`{*rest}`) placeholders, and return types other than `Task`/`ValueTask`

If the implicit body ever surprises you, add `[NTBody]` (or `[NTQuery]`) explicitly.

#### Files

A `Stream` parameter (or `IEnumerable<Stream>`, `List<Stream>` etc.) makes the request `multipart/form-data`. `[NTFile]` names the string parameters holding its content type (required) and file name; for a collection of streams they're collections too, one item per stream. Each file is a part named after its parameter (`[NTAliasAs]` applies), simple values become form fields beside them (written like query values, collections as repeated fields), and other complex parameters JSON fields. Route values stay in the route, and `[NTQuery]` keeps a value in the query string. Keeping values out of the URL avoids its length limit, and keeps them out of server and proxy logs:

```csharp
[NTHttpPost("/api/items/{id}/import")]
Task<INTResult> ImportAsync(int id, [NTFile(ContentType = nameof(contentType), FileName = nameof(fileName))] Stream file, string contentType, string fileName);

[NTHttpPost("/api/items/{id}/attachments")]
Task<INTResult> AttachAsync(int id, [NTFile(ContentType = nameof(contentTypes), FileName = nameof(fileNames))] IReadOnlyList<Stream> files,
    IReadOnlyList<string> contentTypes, IReadOnlyList<string> fileNames, IEnumerable<AttachmentInfo> details, string? note = null);
```

- **Client:** any file name arrives as it is, quotes and non-English letters included. The content types and file names must line up one to one with the streams, or the call throws `ArgumentException` before sending (and a malformed content type throws `FormatException`). Without a `FileName` the part is sent under the parameter's name, with warning **NTBC0014**. The streams stay yours: dispose them after the call.
- **Server:** your class gets each upload's `OpenReadStream()`, and the parameters `[NTFile]` names are filled from the upload's own content type and file name, so they always match. Both come from the client, so treat them as untrusted: never build a path from the file name (`Path.GetFileName` at the very least). A missing non-nullable file or field is a 400, and so is malformed JSON in a field.
- **Antiforgery:** file endpoints check the page's antiforgery token, which generated Blazor clients send (see [Antiforgery](#antiforgery)).

#### Streams (server-sent events)

A method whose value is `IAsyncEnumerable<T>` streams it as the server produces it:

```csharp
[NTHttpGet("/api/jobs/{id}/progress")] Task<IAsyncEnumerable<Progress>> WatchAsync(int id, CancellationToken cancellationToken = default);
[NTHttpPost("/api/items/{id}/uploads")] Task<INTResult<IAsyncEnumerable<Progress>>> UploadAsync(int id, [NTFile(ContentType = nameof(types))] List<Stream> files, List<string> types);
```

- **Server:** without a converter the endpoint returns `TypedResults.ServerSentEvents(...)`, one JSON event per item (a string item is sent as text). With result types, register a converter that's more specific than the general one, such as `Task<IResult> ToServerSentEventsAsync<T>(Task<INTResult<IAsyncEnumerable<T>>>)` returning `TypedResults.ServerSentEvents(result.Value)` on success and `result.ToIResult()` otherwise.
- **Client:** `ContractHttp.StreamAsync` asks for `text/event-stream` (or a JSON array), returns once the headers arrive, and parses items as they come. In a stream of `string`, server-sent events turn every line break into `\n`; stream an object with the text in it to keep `\r\n`. The enumerable owns the response once you start enumerating: finishing, or disposing the enumerator after the first item is requested, releases it. If you might not enumerate at all, dispose the `IContractResponse`, which releases it in every case (and ends a stream in progress). So a client converter must not dispose a successful streamed response, e.g. `ToNTStreamAsync<T>(Task<IContractResponse<IAsyncEnumerable<T>>>)` that disposes only failures. The default `ContractResponses.ContentAsync` already leaves it open.
- The contract method must return a task of the stream; a bare `IAsyncEnumerable<T>` return type isn't supported.

## Results and converters

A contract can return a result type, such as NTResult's `INTResult<T>`, instead of throwing. Register the classes whose static methods convert results in each of `WebApp` and `WebApp.Client` (the attribute is generated into each project that references the generator, and only applies there):

```csharp
// WebApp.Client
using NT.Blazor.Contracts;

[assembly: ContractConverters(typeof(ContractResults))]   // IContractResponse<T> → INTResult<T> (below)
```

```csharp
// WebApp
using NT.Blazor.Contracts;

[assembly: ContractConverters(
    typeof(NTResult.AspNetCore.Http.Ext.IResultExt),   // INTResult<T> → IResult
    typeof(NTResult.NTResult))]                        // decorator: Exception → failed INTResult<T>
```

```csharp
public interface IItemRepository
{
    [NTHttpGet("/api/items/{id}")] Task<INTResult<Item>> GetAsync(int id);
    [NTHttpDelete("/api/items/{id}")] Task<INTResult> DeleteAsync(int id);
}
```

The client converter adapts `IContractResponse` to NTResult. Put it in `WebApp.Client`:

```csharp
public static class ContractResults
{
    public static async Task<INTResult<T>> ToNTResultAsync<T>(Task<IContractResponse<T>> response)
    {
        using var result = await response.ConfigureAwait(false);
        return result.IsSuccessful ? NTResult.Success(result.Content!) : NTResult.Failure<T>(ToError(result));
    }

    public static async Task<INTResult> ToNTResultAsync(Task<IContractResponse> response)
    {
        using var result = await response.ConfigureAwait(false);
        return result.IsSuccessful ? NTResult.Successful : NTResult.Failure(ToError(result));
    }

    // Private, so it isn't a converter candidate. Read (result.Error as ContractException)?.Content for problem details.
    private static Exception ToError(IContractResponse result) => result.StatusCode switch
    {
        HttpStatusCode.Unauthorized => new UnauthorizedAccessException(result.Error?.Message),
        HttpStatusCode.Forbidden => new ForbiddenException(result.Error?.Message),
        HttpStatusCode.NotFound => new NotFoundException(result.Error?.Message),
        _ => result.Error!,
    };
}
```

The generator matches converters by signature, so any static method of a registered class with the right shape works. Extra parameters must be optional.

| Where | Shape | Used for |
|---|---|---|
| Client | `R Convert(IContractResponse<X>)` or `Task<R> Convert(Task<IContractResponse<X>>)` (`IContractResponse` for no value) | Turning the transport's response into the contract's `Task<R>`. Without a match the default `ContractResponses` applies, which expects `R` as the response body. |
| Server | `IResult Convert(R)` or `Task<IResult> Convert(Task<R>)` | Turning what your class returns into the HTTP response. Without a match the value is returned as JSON. |
| Server decorator | `R Fail(Exception)` or `R Fail(ContractAccess)` | Returning a failed result when the user may not call the method, instead of throwing `UnauthorizedAccessException`. |

- The task-shaped form wins over the value-shaped one, then the most specific parameter type (`Task<IContractResponse<IAsyncEnumerable<T>>>` over `Task<IContractResponse<T>>`), then the least generic method. Two equally good matches fail the build with **NTBC0011**; implement that method yourself, or register fewer classes.
- With NTResult, failures cross HTTP as problem details (`NotFoundException` → `404`) and the adapter above turns them back into failed results: `401` → `UnauthorizedAccessException`, `403` → `ForbiddenException`, `404` → `NotFoundException`.
- The `Exception` failure factory gets an `UnauthorizedAccessException` for both denied cases. To tell "not signed in" from "forbidden" in-process, register a factory that takes `ContractAccess`:

  ```csharp
  public static class Failures
  {
      public static INTResult<T> Fail<T>(ContractAccess access) => NTResult.Failure<T>(access == ContractAccess.Forbidden
          ? new ForbiddenException("Forbidden")
          : ContractAuthorizerExtensions.CreateException(access));
  }
  ```

  Register `Failures` instead of `NTResult.NTResult`, or the two would be ambiguous. Add a non-generic `Fail` for `INTResult`.

## API versioning

Versions are declared on the interface with [Asp.Versioning](https://github.com/dotnet/aspnet-api-versioning)'s attributes. Use `[NTApiVersion]` and `[NTApiVersionNeutral]` from the Abstractions package, which, unlike Asp.Versioning's own, can be applied to interfaces:

```csharp
[NTApiVersion(1.0), NTApiVersion("2.0")]
public interface IThingRepository
{
    [NTHttpGet("/api/v{version:apiVersion}/things")]         Task<string> ListAsync();     // → /api/v2.0/things
    [NTHttpGet("/api/things/count")]                         Task<int> CountAsync();       // → /api/things/count?api-version=2.0
    [NTHttpGet("/api/things/legacy"), MapToApiVersion(1.0)]  Task<string> LegacyAsync();   // → ?api-version=1.0
    [NTHttpGet("/api/things/health"), NTApiVersionNeutral]   Task<string> HealthAsync();   // no version
}
```

- **Server:** each versioned contract is mapped as its own Asp.Versioning API with the declared versions (`Deprecated = true` makes a version deprecated), and `[MapToApiVersion]` narrows a method. `WebApp` needs the `Asp.Versioning.Http` package and `builder.Services.AddApiVersioning()`; without the package the build fails with **NTBC0012**.
- **Client:** each method calls the highest version it supports: its `[MapToApiVersion]`/`[NTApiVersion]` versions, otherwise the interface's. The version goes in the `{...:apiVersion}` route segment if there is one, otherwise in the `api-version` query string, which are Asp.Versioning's default readers. If you configure other readers on the server, keep one of these.
- A version-neutral method can't have an `{...:apiVersion}` segment, because the client would have nothing to put in it (**NTBC0013**).
- A version Asp.Versioning can't read, such as `"2023-99-99"` or `"v1"`, fails the build with **NTBC0019**. Write a number (`"2.0"`), a date (`"2024-06-30"`) or both (`"2024-06-30.2.0"`), with an optional status that starts with a letter (`"2.0-beta.1"`).
- The version segment is never bound to a method parameter: a parameter with the same name, such as `uint version`, is an ordinary query value.

## Diagnostics

| Id | Severity | Meaning |
|---|---|---|
| NTBC0001 | Error | `[GenerateHttpClient]` class isn't `partial` |
| NTBC0002 | Error | Class is nested, generic, static or abstract |
| NTBC0003 | Error | Couldn't determine the contract (none, or several interfaces with routes; pass `typeof(IContract)` to the attribute) |
| NTBC0004 | Warning | Client: contract method can't be sent over HTTP (reason in message) |
| NTBC0005 | Warning | Server: endpoint skipped (reason in message) |
| NTBC0006 | Error | Server: contract method isn't `Task`/`ValueTask`-returning, so authorization can't run before it |
| NTBC0007 | Error | Server: two endpoints share a name; add `[DisplayName]` to one of the interface methods or `[EndpointName]` to its implementation |
| NTBC0008 | Warning | Server: `[Authorize]`/`[AllowAnonymous]` on the implementation class or its methods is ignored; move it to the interface |
| NTBC0009 | Warning | Overloads of a method have different authorization rules, so no `CanXAsync()` check was generated for them |
| NTBC0010 | Warning | Component: a call to a method that requires authorization isn't guarded (see [Unguarded calls](#unguarded-calls-ntbc0010)) |
| NTBC0011 | Error | Several registered converters match a method equally well (see [Results and converters](#results-and-converters)) |
| NTBC0012 | Error | Server: the contract declares API versions but `Asp.Versioning.Http` isn't referenced |
| NTBC0013 | Error | A version-neutral method's route has an `{...:apiVersion}` segment |
| NTBC0014 | Warning | A file's `[NTFile]` names no `FileName`, so the part is sent under the parameter's name |
| NTBC0015 | Error | Client: a primary constructor has no `HttpClient` parameter to build `_api` from |
| NTBC0016 | Warning | Server: an MVC filter (or `[IgnoreAntiforgeryToken]`) on the implementation class or its methods is ignored, because generated endpoints don't run MVC filters (see [Endpoint attributes](#endpoint-attributes)) |
| NTBC0017 | Warning | A contract call's `HttpResponseMessage` is never disposed, so its connection stays in use (see [Client](#client)) |
| NTBC0018 | Error | The project references a different version of `NT.Blazor.Contracts.Abstractions` than the generator's (see [Setup](#setup)) |
| NTBC0019 | Error | An `[NTApiVersion]`, `[ApiVersion]` or `[MapToApiVersion]` on the contract holds a version Asp.Versioning can't read (see [API versioning](#api-versioning)) |

## License

MIT. See [LICENSE](https://github.com/NT-Technologies/NT.Blazor.Contracts/blob/HEAD/LICENSE), and [CHANGELOG](https://github.com/NT-Technologies/NT.Blazor.Contracts/blob/HEAD/CHANGELOG.md) for what changed in each version. To build or test the library itself, see [CONTRIBUTING](https://github.com/NT-Technologies/NT.Blazor.Contracts/blob/HEAD/CONTRIBUTING.md).
