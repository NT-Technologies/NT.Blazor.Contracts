# Recipes

Short answers to "how do I...?", each with the code it takes. They assume the layout from the [README's quick start](README.md#quick-start): the contract in `WebApp.Shared`, a `[GenerateEndpoints]` class in `WebApp`, and the client `WebApp.Client` generates for each contract. A recipe that customises the client declares a `[GenerateHttpClient]` partial class, which replaces the generated one. The README has the full rules behind each one.

The examples use these DTOs:

```csharp
public record ItemDto(int Id, string Name);

public class ItemSearch
{
    public string? Text { get; set; }
    public int Page { get; set; } = 1;
    public int[]? Ids { get; set; }
}
```

## Contents

**Routes and parameters**
- [Put a value in the route](#put-a-value-in-the-route)
- [Send values in the query string](#send-values-in-the-query-string)
- [Send an object as query values](#send-an-object-as-query-values)
- [Use a different name on the wire](#use-a-different-name-on-the-wire)
- [Send headers](#send-headers)
- [Send a JSON body](#send-a-json-body)
- [Patch with JSON Patch](#patch-with-json-patch)
- [Search with a body (HTTP QUERY)](#search-with-a-body-http-query)
- [Share route prefixes between contracts](#share-route-prefixes-between-contracts)

**Files and streams**
- [Upload a file](#upload-a-file)
- [Upload several files with details](#upload-several-files-with-details)
- [Download a file](#download-a-file)
- [Stream items as the server produces them](#stream-items-as-the-server-produces-them)
- [Show a download's progress](#show-a-downloads-progress)
- [Show an upload's progress](#show-an-uploads-progress)

**Authorization**
- [Require sign-in, with one anonymous method](#require-sign-in-with-one-anonymous-method)
- [Require a policy or a role on one method](#require-a-policy-or-a-role-on-one-method)
- [Use an attribute that carries its own requirement](#use-an-attribute-that-carries-its-own-requirement)
- [Show a button only to users who can use it](#show-a-button-only-to-users-who-can-use-it)
- [Check who owns a record](#check-who-owns-a-record)

**Client**
- [Write one method yourself](#write-one-method-yourself)
- [Inject services into the client class](#inject-services-into-the-client-class)
- [Add a header to every request](#add-a-header-to-every-request)
- [Retry failed requests](#retry-failed-requests)
- [Handle errors in a component](#handle-errors-in-a-component)
- [Read the status code or headers](#read-the-status-code-or-headers)
- [Change the JSON settings](#change-the-json-settings)

**Server**
- [Keep a method off HTTP](#keep-a-method-off-http)
- [Rate limit, feature gate or cache an endpoint](#rate-limit-feature-gate-or-cache-an-endpoint)
- [Apply a convention to every endpoint](#apply-a-convention-to-every-endpoint)
- [Let callers without a Blazor page in](#let-callers-without-a-blazor-page-in)
- [Document endpoints in OpenAPI](#document-endpoints-in-openapi)
- [Give two methods with the same name different endpoint names](#give-two-methods-with-the-same-name-different-endpoint-names)
- [Version an API](#version-an-api)

**Results**
- [Return results instead of throwing](#return-results-instead-of-throwing)

---

## Routes and parameters

### Put a value in the route

Name the parameter in the template. Route constraints work as in any minimal API.

```csharp
[NTHttpGet("/api/items/{id:int}")]                   Task<ItemDto> GetAsync(int id, CancellationToken cancellationToken = default);
[NTHttpGet("/api/items/by-key/{key:guid}")]          Task<ItemDto> GetByKeyAsync(Guid key);
[NTHttpDelete("/api/items/{id:int}/tags/{tag}")]     Task RemoveTagAsync(int id, string tag);
```

`CancellationToken` is never sent. On the server it's the request's `RequestAborted`.

### Send values in the query string

Simple values that aren't in the route go in the query string, and collections repeat the key (`ids=1&ids=2`). Give optional values a default.

```csharp
[NTHttpGet("/api/items")]
Task<ItemDto[]> ListAsync(string? text = null, int page = 1, int[]? ids = null, DateOnly? since = null);
```

### Send an object as query values

Mark a class `[NTQuery]` to send its settable properties as query values. A GET does this without the attribute too, but the attribute makes it explicit.

```csharp
[NTHttpGet("/api/items/search")]
Task<ItemDto[]> SearchAsync([NTQuery] ItemSearch search);
```

Its properties must be simple values or arrays of them. For anything else, give the type a static `BindAsync(HttpContext)` that reads the query itself.

### Use a different name on the wire

```csharp
[NTHttpGet("/api/items/count")]
Task<int> CountAsync([NTAliasAs("q")] string? filter = null);   // /api/items/count?q=...
```

### Send headers

`[NTHeader]` sends a parameter as a header. `[NTHeaders]` adds fixed headers to one method, or to every method when it's on the interface.

```csharp
[NTHeaders("X-Api-Client: web")]
public interface IItemRepository
{
    [NTHttpPut("/api/items/{id}")]
    Task UpdateAsync(int id, [NTBody] ItemDto item, [NTHeader("If-Match")] string? etag = null);
}
```

### Send a JSON body

A single complex parameter on POST, PUT, PATCH or QUERY is the body. `[NTBody]` makes it explicit, and is needed for a `string` body.

```csharp
[NTHttpPost("/api/items")]          Task<ItemDto> AddAsync(ItemDto item);
[NTHttpPost("/api/items/notes")]    Task AddNoteAsync([NTBody] string note);
```

### Patch with JSON Patch

Use a JSON Patch type that `System.Text.Json` can serialize, such as `SystemTextJsonPatch`'s, and set the content type:

```csharp
[NTHttpPatch("/api/items/{id}"), NTHeaders("Content-Type: application/json-patch+json")]
Task<ItemDto> PatchAsync(int id, JsonPatchDocument<ItemDto> patch);
```

### Search with a body (HTTP QUERY)

A QUERY request is a safe, repeatable read that carries its input in the body, so long filters don't hit URL limits:

```csharp
[NTHttpQuery("/api/items/find")]
Task<ItemDto[]> FindAsync(ItemSearch search);
```

QUERY endpoints don't appear in the OpenAPI document, because OpenAPI 3.1 has no QUERY operation.

### Share route prefixes between contracts

Routes are constants, so interpolated constants work:

```csharp
public static class Routes
{
    public const string Items = "/api/items";
}

[NTHttpGet($"{Routes.Items}/{{id:int}}")]
Task<ItemDto> GetAsync(int id);
```

## Files and streams

### Upload a file

A `Stream` parameter makes the request `multipart/form-data`. `[NTFile]` names the parameters that carry its content type (required) and file name. Other simple values go as form fields beside the file.

```csharp
[NTHttpPost("/api/items/{id}/image")]
Task UploadImageAsync(int id, [NTFile(ContentType = nameof(contentType), FileName = nameof(fileName))] Stream image, string contentType, string fileName, string? caption = null);
```

From a Blazor `InputFile`:

```csharp
private async Task OnFileSelected(InputFileChangeEventArgs e)
{
    await using var stream = e.File.OpenReadStream(maxAllowedSize: 10_000_000);
    await Repository.UploadImageAsync(_id, stream, e.File.ContentType, e.File.Name);
}
```

On the server, `image` is the upload's stream, and `contentType` and `fileName` come from the upload. Both come from the browser, so never build a file path from `fileName`.

### Upload several files with details

Use a list of streams, with matching lists of content types and file names. Complex values beside the files go as JSON form fields.

```csharp
[NTHttpPost("/api/items/{id}/attachments")]
Task AttachAsync(int id, [NTFile(ContentType = nameof(contentTypes), FileName = nameof(fileNames))] IReadOnlyList<Stream> files,
    IReadOnlyList<string> contentTypes, IReadOnlyList<string> fileNames, IEnumerable<ItemDto> details);
```

### Download a file

Return a file type of your own, and register a converter on each side: the server's sends it as a file, and the client's reads it back from the response.

```csharp
// WebApp.Shared
public record FileDownload(string Name, string ContentType, byte[] Content);

[NTHttpGet("/api/items/{id}/export")]
Task<FileDownload> ExportAsync(int id);
```

```csharp
// WebApp
[assembly: ContractConverters(typeof(ServerFiles))]

public static class ServerFiles
{
    public static IResult ToFile(FileDownload file) => TypedResults.File(file.Content, file.ContentType, file.Name);
}
```

```csharp
// WebApp.Client
[assembly: ContractConverters(typeof(ClientFiles))]

public static class ClientFiles
{
    public static async Task<FileDownload> ToFileAsync(Task<IContractResponse<Stream>> response)
    {
        using var result = await response;
        if (!result.IsSuccessful)
        {
            throw ContractResponses.ToException(result);
        }

        var headers = result.Response!.Content.Headers;
        using var buffer = new MemoryStream();
        await result.Content!.CopyToAsync(buffer);
        return new FileDownload(headers.ContentDisposition?.FileNameStar ?? headers.ContentDisposition?.FileName ?? "", headers.ContentType?.ToString() ?? "", buffer.ToArray());
    }
}
```

The server method just returns `new FileDownload("report.csv", "text/csv", bytes)`, and a component gets the same object in every render mode.

A contract method's return type must be something the server class can return. `Stream`, `HttpResponseMessage` and `IContractResponse` are client-side types: the server would try to send them as JSON, and fail.

### Stream items as the server produces them

Server-sent events are for methods that return `IAsyncEnumerable<T>`, in a task (`Task<IAsyncEnumerable<T>>`) or a result type (`Task<INTResult<IAsyncEnumerable<T>>>`), and only those. Every other method, uploads and downloads included, is one request and one response. The endpoint sends one event per item, and the client yields each item as it arrives.

```csharp
// Contract
[NTHttpGet("/api/jobs/{id}/progress")]
Task<IAsyncEnumerable<int>> WatchAsync(int id, CancellationToken cancellationToken = default);

// Server
public Task<IAsyncEnumerable<int>> WatchAsync(int id, CancellationToken cancellationToken) => Task.FromResult(Progress(cancellationToken));

private static async IAsyncEnumerable<int> Progress([EnumeratorCancellation] CancellationToken cancellationToken)
{
    for (var percent = 0; percent <= 100; percent += 10)
    {
        await Task.Delay(500, cancellationToken);
        yield return percent;
    }
}

// Component
await foreach (var percent in await Repository.WatchAsync(jobId, _cts.Token))
{
    _percent = percent;
    StateHasChanged();
}
```

Enumerating to the end, or breaking out of the loop, closes the connection.

### Show a download's progress

Only when a page should show progress: return the file as `IAsyncEnumerable` chunks instead of one [file](#download-a-file), each chunk carrying the file's total size. The component adds up the chunks and shows how far it has got:

```csharp
// WebApp.Shared
public record FileChunk(string Name, long Size, byte[] Data);

[NTHttpGet("/api/items/{id}/export/progress")]
Task<IAsyncEnumerable<FileChunk>> DownloadWithProgressAsync(int id, CancellationToken cancellationToken = default);
```

```csharp
// WebApp
public Task<IAsyncEnumerable<FileChunk>> DownloadWithProgressAsync(int id, CancellationToken cancellationToken) => Task.FromResult(ReadChunks(id, cancellationToken));

private static async IAsyncEnumerable<FileChunk> ReadChunks(int id, [EnumeratorCancellation] CancellationToken cancellationToken)
{
    await using var file = File.OpenRead(ExportPath(id));
    var buffer = new byte[64 * 1024];
    int read;
    while ((read = await file.ReadAsync(buffer, cancellationToken)) > 0)
    {
        yield return new FileChunk($"export-{id}.csv", file.Length, buffer[..read]);
    }
}
```

```razor
<progress max="@_size" value="@_received"></progress>

@code {
    private long _received;
    private long _size;

    private async Task DownloadAsync()
    {
        using var file = new MemoryStream();
        await foreach (var chunk in await Repository.DownloadWithProgressAsync(_id))
        {
            await file.WriteAsync(chunk.Data);
            (_received, _size) = (file.Length, chunk.Size);
            StateHasChanged();
        }

        // file now holds the whole download: save it, show it, or hand it to JavaScript
    }
}
```

Each chunk travels as base64 JSON, about a third bigger than the file, so keep this for files where progress matters. It works the same in every render mode: on the server the component enumerates the chunks in-process.

### Show an upload's progress

Only when a page should show progress: have the upload method return `IAsyncEnumerable` progress instead of nothing, and report how far the server has read through the files:

```csharp
// WebApp.Shared
public record UploadProgress(string FileName, long BytesRead, bool Done);

[NTHttpPost("/api/items/{id}/import")]
Task<IAsyncEnumerable<UploadProgress>> ImportWithProgressAsync(int id, [NTFile(ContentType = nameof(contentTypes), FileName = nameof(fileNames))] IReadOnlyList<Stream> files,
    IReadOnlyList<string> contentTypes, IReadOnlyList<string> fileNames, CancellationToken cancellationToken = default);
```

```csharp
// WebApp
public Task<IAsyncEnumerable<UploadProgress>> ImportWithProgressAsync(int id, IReadOnlyList<Stream> files, IReadOnlyList<string> contentTypes, IReadOnlyList<string> fileNames, CancellationToken cancellationToken) =>
    Task.FromResult(Import(files, fileNames, cancellationToken));

private static async IAsyncEnumerable<UploadProgress> Import(IReadOnlyList<Stream> files, IReadOnlyList<string> fileNames, [EnumeratorCancellation] CancellationToken cancellationToken)
{
    var buffer = new byte[64 * 1024];
    for (var i = 0; i < files.Count; i++)
    {
        long total = 0;
        int read;
        while ((read = await files[i].ReadAsync(buffer, cancellationToken)) > 0)
        {
            total += read;   // process the bytes here
            yield return new UploadProgress(fileNames[i], total, false);
        }

        yield return new UploadProgress(fileNames[i], total, true);
    }
}
```

```razor
<InputFile OnChange="ImportAsync" multiple />
<p>@_progress</p>

@code {
    private string? _progress;

    private async Task ImportAsync(InputFileChangeEventArgs e)
    {
        var files = e.GetMultipleFiles();
        var streams = files.Select(f => f.OpenReadStream(maxAllowedSize: 100_000_000)).ToList();
        try
        {
            await foreach (var progress in await Repository.ImportWithProgressAsync(_id, streams, files.Select(f => f.ContentType).ToList(), files.Select(f => f.Name).ToList()))
            {
                var size = files.First(f => f.Name == progress.FileName).Size;
                _progress = progress.Done ? $"{progress.FileName} imported" : $"{progress.FileName}: {100 * progress.BytesRead / size}%";
                StateHasChanged();
            }
        }
        finally
        {
            foreach (var stream in streams)
            {
                await stream.DisposeAsync();
            }
        }
    }
}
```

- The events report how far the server has processed the files, which is what usually takes the time (parsing, importing). Over HTTP, ASP.NET receives the whole form before the method runs, so the events start once the upload has arrived.
- Keep the streams open until the loop ends: on the server the method reads them while you enumerate.
- The component knows each file's size (`IBrowserFile.Size`), so the server only sends a byte count.
- Uploads check the antiforgery token, which generated Blazor clients send (see [Let callers without a Blazor page in](#let-callers-without-a-blazor-page-in)).

## Authorization

### Require sign-in, with one anonymous method

Put `[NTAuthorize]` on the interface and ASP.NET's `[AllowAnonymous]` on the exception:

```csharp
[NTAuthorize]
public interface IItemRepository
{
    [NTHttpGet("/api/items/{id}"), AllowAnonymous] Task<ItemDto> GetAsync(int id);
    [NTHttpPost("/api/items")]                     Task<ItemDto> AddAsync(ItemDto item);
}
```

The same rules apply to HTTP calls (through `UseAuthorization()`) and to in-process calls from server rendering (through the generated decorator, which throws `UnauthorizedAccessException`).

### Require a policy or a role on one method

Method attributes add to the interface's, as action attributes add to a controller's:

```csharp
[NTAuthorize]
public interface IItemRepository
{
    [NTHttpDelete("/api/items/{id}"), NTAuthorize(Policy = "CanDelete")] Task DeleteAsync(int id);
    [NTHttpPost("/api/items/import"), NTAuthorize(Roles = "Admin,Operator")] Task ImportAsync(ItemDto[] items);
}
```

Register the policies with `AddAuthorization` on the server, as usual.

### Use an attribute that carries its own requirement

An `[Authorize]` subclass that implements `IAuthorizationRequirementData` works on the interface or a method, with no named policy:

```csharp
public record MinimumAgeRequirement(int Age) : IAuthorizationRequirement;   // with an AuthorizationHandler<MinimumAgeRequirement> registered on the server

[AttributeUsage(AttributeTargets.Interface | AttributeTargets.Method)]
public sealed class MinimumAgeAttribute(int age) : AuthorizeAttribute, IAuthorizationRequirementData
{
    public int Age { get; } = age;

    public IEnumerable<IAuthorizationRequirement> GetRequirements() => [new MinimumAgeRequirement(Age)];
}

[NTHttpPost("/api/orders"), MinimumAge(18)] Task OrderAsync(ItemDto item);
```

The generator rebuilds the attribute from source, so it must be `public` with a public constructor.

### Show a button only to users who can use it

Every method that requires authorization gets a `CanXAsync()` check on `IContractAuthorizer<TContract>`:

```razor
@inject IItemRepository Repository
@inject IContractAuthorizer<IItemRepository> Permissions

@if (_canDelete)
{
    <button @onclick="() => Repository.DeleteAsync(Id)">Delete</button>
}

@code {
    [Parameter] public int Id { get; set; }
    private bool _canDelete;

    protected override async Task OnInitializedAsync() => _canDelete = await Permissions.CanDeleteAsync();
}
```

For the check to work in WebAssembly, call `AddAuthorizationCore()` with the same policies in `WebApp.Client`, and send the claims to the browser: `AddAuthenticationStateSerialization(o => o.SerializeAllClaims = true)` on the server and `AddAuthenticationStateDeserialization()` on the client. The check is only a UI hint; the server still enforces the rule.

Warning **NTBC0010** reports a call to such a method that isn't behind a check like this, an `<AuthorizeView>` or a page-level `[Authorize]`.

### Check who owns a record

Attributes can't see the record, so check inside the server method with `IAuthorizationService`. The method needs the signed-in user, which comes from different places on each path: `HttpContext.User` for HTTP calls and prerendering, and `AuthenticationStateProvider` in an interactive server circuit (which throws if you call it during an HTTP request). A small scoped service gathers both, following [ASP.NET's own pattern](https://learn.microsoft.com/aspnet/core/blazor/security/additional-scenarios):

```csharp
// WebApp
public sealed class CurrentUser
{
    public ClaimsPrincipal User { get; set; } = new(new ClaimsIdentity());
}

public sealed class CurrentUserCircuitHandler(AuthenticationStateProvider authentication, CurrentUser current) : CircuitHandler, IDisposable
{
    public override Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        authentication.AuthenticationStateChanged += Update;
        Update(authentication.GetAuthenticationStateAsync());
        return Task.CompletedTask;
    }

    public void Dispose() => authentication.AuthenticationStateChanged -= Update;

    private async void Update(Task<AuthenticationState> state) => current.User = (await state).User;
}
```

```csharp
// WebApp Program.cs
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<CircuitHandler, CurrentUserCircuitHandler>();
...
app.UseAuthentication();
app.Use((context, next) =>
{
    context.RequestServices.GetRequiredService<CurrentUser>().User = context.User;
    return next(context);
});
```

```csharp
[GenerateEndpoints]
public class ItemRepository(AppDbContext db, IAuthorizationService authorization, CurrentUser current) : IItemRepository
{
    public async Task DeleteAsync(int id)
    {
        var item = await db.Items.FindAsync(id) ?? throw new KeyNotFoundException();
        if (!(await authorization.AuthorizeAsync(current.User, item, "IsOwner")).Succeeded)
        {
            throw new UnauthorizedAccessException();
        }

        db.Items.Remove(item);
        await db.SaveChangesAsync();
    }
}
```

## Client

### Write one method yourself

Declare a `[GenerateHttpClient]` partial class for the contract, which replaces the generated client, and write the method in it; the generator skips it. Call the generated `_api` for the HTTP part:

```csharp
[GenerateHttpClient]
public partial class ItemRepository : IItemRepository
{
    public Task<ItemDto> AddAsync(ItemDto item)
    {
        if (string.IsNullOrWhiteSpace(item.Name))
        {
            throw new ArgumentException("An item needs a name.", nameof(item));
        }

        return ContractResponses.ContentAsync(_api.AddAsync(item));
    }
}
```

The client class is a typed `HttpClient`, created for each injection, so keep state that should outlive it, such as a cache, in a service of its own.

### Inject services into the client class

Use a primary constructor with an `HttpClient` parameter. The generator builds `_api` from it (error **NTBC0015** without one):

```csharp
[GenerateHttpClient]
public partial class ItemRepository(HttpClient http, ILogger<ItemRepository> logger) : IItemRepository
{
    public async Task<ItemDto> AddAsync(ItemDto item)
    {
        logger.LogInformation("Adding {Name}", item.Name);
        return await ContractResponses.ContentAsync(_api.AddAsync(item));
    }
}
```

### Add a header to every request

Write a `DelegatingHandler` and add it through `ConfigureHttpClient`, which runs once for each generated client. Each request says which contract and method sent it:

```csharp
public class ClientVersionHandler : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Add("X-Client-Version", "1.0");
        if (request.Options.TryGetValue(ContractHttp.MethodKey, out var method))
        {
            request.Headers.Add("X-Client-Method", method);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
```

```csharp
// WebApp.Client Program.cs
builder.Services.AddTransient<ClientVersionHandler>();
builder.Services.AddNTContracts(options =>
{
    options.BaseAddress = new Uri(builder.HostEnvironment.BaseAddress);
    options.ConfigureHttpClient = client => client.AddHttpMessageHandler<ClientVersionHandler>();
});
```

A Blazor Web App signed in with a cookie needs no handler for authentication: the browser sends the cookie with every request.

### Retry failed requests

Add the `Microsoft.Extensions.Http.Resilience` package to `WebApp.Client`:

```csharp
builder.Services.AddNTContracts(options =>
{
    options.BaseAddress = new Uri(builder.HostEnvironment.BaseAddress);
    options.ConfigureHttpClient = client => client.AddStandardResilienceHandler();
});
```

### Handle errors in a component

Generated methods throw the same exception for a denied call whether the component runs on the server or in WebAssembly:

```csharp
try
{
    await Repository.DeleteAsync(id);
}
catch (UnauthorizedAccessException)
{
    _message = "You can't delete this item.";   // 401 or 403 over HTTP, or the decorator on the server
}
catch (ContractException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
{
    _message = "Already deleted.";             // other unsuccessful statuses, with the body in ex.Content
}
catch (HttpRequestException)
{
    _message = "Can't reach the server.";      // no response at all
}
```

On the server (prerendering and interactive server rendering) your class is called directly, so it throws its own exceptions instead of `ContractException`. To handle failures the same way everywhere, return results instead (see [Return results instead of throwing](#return-results-instead-of-throwing)).

### Read the status code or headers

Write the method yourself in the client class. The generated `_api` returns the whole response (`IContractResponse<T>`) without throwing, so you can read the status code and headers. Dispose it:

```csharp
// WebApp.Shared
[NTHttpGet("/api/items/{id}/optional")]
Task<ItemDto?> GetOrDefaultAsync(int id);

// WebApp.Client
[GenerateHttpClient]
public partial class ItemRepository : IItemRepository
{
    public async Task<ItemDto?> GetOrDefaultAsync(int id)
    {
        using var response = await _api.GetOrDefaultAsync(id);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        if (!response.IsSuccessful)
        {
            throw ContractResponses.ToException(response);
        }

        var lastModified = response.Response!.Content.Headers.LastModified;   // any header
        return response.Content;
    }
}
```

The contract itself keeps a type the server class can return (here `ItemDto?`), not `IContractResponse`.

### Change the JSON settings

Clients start from the web defaults. Change them in the partial `ConfigureJson` hook, and make the same change on the server, which uses its own `JsonOptions`:

```csharp
// WebApp.Client
[GenerateHttpClient]
public partial class ItemRepository : IItemRepository
{
    static partial void ConfigureJson(JsonSerializerOptions options) => options.Converters.Add(new JsonStringEnumConverter());
}

// WebApp Program.cs
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
```

A trimmed WebAssembly app with reflection-based JSON turned off needs a source-generated context: `options.TypeInfoResolverChain.Insert(0, AppJsonContext.Default)`.

## Server

### Keep a method off HTTP

`[ExcludeEndpoint]` on the implementation maps no endpoint for it. In-process calls still go through authorization:

```csharp
[GenerateEndpoints]
public class ItemRepository : IItemRepository
{
    [ExcludeEndpoint]
    public Task RebuildIndexAsync() => ...;
}
```

If the contract method has no HTTP attribute at all, mark the server implementation like this (warning **NTBC0005** otherwise), and write the method in the client class too, since there's no route to send it to (warning **NTBC0004** otherwise):

```csharp
// WebApp.Shared
Task RebuildIndexAsync();

// WebApp.Client
public Task RebuildIndexAsync() => throw new NotSupportedException("Only the server rebuilds the index.");
```

### Rate limit, feature gate or cache an endpoint

Endpoint attributes on the server class or its methods apply to the endpoints, as they would to a controller:

```csharp
[GenerateEndpoints, Tags("Items")]
public class ItemRepository : IItemRepository
{
    [EnableRateLimiting("per-user")]
    public Task<ItemDto> AddAsync(ItemDto item) => ...;

    [FeatureGate("BulkImport"), RequestSizeLimit(50_000_000)]
    public Task ImportAsync(ItemDto[] items) => ...;

    [OutputCache(Duration = 60)]
    public Task<ItemDto[]> ListAsync(string? text, int page, int[]? ids, DateOnly? since) => ...;
}
```

The usual middleware still has to be added: `UseRateLimiter()`, `UseOutputCache()`, and so on. `[FeatureGate]` needs `Microsoft.FeatureManagement.AspNetCore` 4 or later. MVC-only filters (`[ServiceFilter]`, action filters) are ignored with warning **NTBC0016**.

### Apply a convention to every endpoint

`MapNTContracts()` returns a convention builder for every generated endpoint:

```csharp
app.MapNTContracts()
    .RequireCors("frontend")
    .AddEndpointFilter(async (context, next) =>
    {
        var started = Stopwatch.GetTimestamp();
        var result = await next(context);
        context.HttpContext.Response.Headers["Server-Timing"] = $"app;dur={Stopwatch.GetElapsedTime(started).TotalMilliseconds}";
        return result;
    });
```

A convention needs its middleware, as for any endpoint: `RequireCors` needs `app.UseCors()` before `UseAuthorization()`. Server-side Blazor calls the class in-process and doesn't see these conventions, so put authorization on the contract rather than in `.RequireAuthorization()` here.

### Let callers without a Blazor page in

Uploads and POSTs with no body check an antiforgery token, which only a Blazor page can send. For scripts, mobile apps or services:

```csharp
app.MapNTContracts().DisableAntiforgery();                // every generated endpoint

[RequireAntiforgeryToken(false)]                          // or one endpoint, on its implementation method
public Task UploadImageAsync(int id, Stream image, string contentType, string fileName, string? caption) => ...;
```

### Document endpoints in OpenAPI

Turn on `<GenerateDocumentationFile>true</GenerateDocumentationFile>` in `WebApp.Shared`, and document the interface:

```csharp
/// <summary>Gets one item.</summary>
/// <param name="id">The item's id.</param>
/// <returns>The item.</returns>
/// <response code="404">No item has that id.</response>
[NTHttpGet("/api/items/{id}")]
Task<ItemDto> GetAsync(int id);
```

With `builder.Services.AddOpenApi()` and `app.MapOpenApi()`, the summary, parameter descriptions and responses appear in the document. The docs stay out of the WebAssembly download.

### Give two methods with the same name different endpoint names

Endpoint names must be unique across the app, so two contracts with a `GetAsync` fail the build with **NTBC0007**. Name one on the interface, or on the implementation:

```csharp
[NTHttpGet("/api/orders/{id}"), DisplayName("Get Order")]   // System.ComponentModel
Task<OrderDto> GetAsync(int id);

[EndpointName("GetOrder")]                                   // or on the implementation method
public Task<OrderDto> GetAsync(int id) => ...;
```

### Version an API

Add `Asp.Versioning.Http` to `WebApp` and call `builder.Services.AddApiVersioning()`. Declare versions on the interface:

```csharp
[NTApiVersion(1.0), NTApiVersion(2.0)]
public interface IItemRepository
{
    [NTHttpGet("/api/v{version:apiVersion}/items")]                  Task<ItemDto[]> ListAsync();       // /api/v2.0/items
    [NTHttpGet("/api/items/legacy"), MapToApiVersion(1.0)]           Task<ItemDto[]> LegacyAsync();     // /api/items/legacy?api-version=1.0
    [NTHttpGet("/api/health"), NTApiVersionNeutral]                  Task<string> HealthAsync();        // no version
}
```

The client calls the highest version each method supports. `[NTApiVersion(1.0, Deprecated = true)]` marks a version deprecated.

## Results

### Return results instead of throwing

Return a result type, such as NTResult's `INTResult<T>`, and register the converters in each project. The server turns results into HTTP responses, the client turns responses back into results, and denied in-process calls return failed results too:

```csharp
// WebApp.Shared
[NTHttpGet("/api/items/{id}")] Task<INTResult<ItemDto>> GetAsync(int id);
[NTHttpDelete("/api/items/{id}")] Task<INTResult> DeleteAsync(int id);

// WebApp
[assembly: ContractConverters(typeof(NTResult.AspNetCore.Http.Ext.IResultExt), typeof(NTResult.NTResult))]

// WebApp.Client
[assembly: ContractConverters(typeof(ContractResults))]
```

`ContractResults` is a small class of your own; the [README](README.md#results-and-converters) has one to copy. The component then checks the result rather than catching:

```csharp
var result = await Repository.DeleteAsync(id);
_message = result.IsSuccessful ? "Deleted." : result.Error.Message;
```
