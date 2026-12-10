using NT.Blazor.Contracts.Scenarios.Dtos;
using NTComponents;
using NTComponents.Virtualization;
using NTResult;
using TnTResult;

namespace NT.Blazor.Contracts.Scenarios.Contracts;

/// <summary>
///     What comes back: text, nested and polymorphic JSON, null successes, pages, files, failures, and server-sent event streams.
/// </summary>
[NTAuthorize, NTApiVersion(1.0)]
public interface IResponseScenarios {

    [NTHttpGet("/api/v{version:apiVersion}/responses/text")]
    Task<string> GetTextAsync(CancellationToken cancellationToken = default);

    [NTHttpGet("/api/v{version:apiVersion}/responses/nested/{id}")]
    Task<NestedDto> GetNestedAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Null for 0.</summary>
    [NTHttpGet("/api/v{version:apiVersion}/responses/optional/{id}")]
    Task<ItemDto?> GetOptionalAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>A circle for odd ids, a square for even ones, null for 0.</summary>
    [NTHttpGet("/api/v{version:apiVersion}/responses/shapes/{id}")]
    Task<INTResult<ShapeDto?>> GetShapeAsync(int id, CancellationToken cancellationToken = default);

    [NTHttpGet("/api/v{version:apiVersion}/responses/pages")]
    Task<ITnTResult<TnTItemsProviderResult<ItemDto>>> GetPageAsync(TnTItemsProviderRequest request, CancellationToken cancellationToken = default);

    [NTHttpGet("/api/v{version:apiVersion}/responses/lists")]
    Task<INTResult<IReadOnlyList<ItemDto>>> GetListAsync(int count, CancellationToken cancellationToken = default);

    [NTHttpGet("/api/v{version:apiVersion}/responses/files")]
    Task<ITnTResult<TnTFileDownload>> GetFileAsync(HashSet<int> ids, CancellationToken cancellationToken = default);

    /// <summary>Not found for 404.</summary>
    [NTHttpGet("/api/v{version:apiVersion}/responses/streams/{id}")]
    Task<INTResult<NTFileDownload>> GetStreamAsync(int id, CancellationToken cancellationToken = default);

    [NTHttpDelete("/api/v{version:apiVersion}/responses/items/{id}")]
    Task<INTResult> DeleteAsync(string id, CancellationToken cancellationToken = default);

    // Read-only collections, arrays, a long beyond double precision, and an element type nested in another class

    [NTHttpGet($"{ScenarioRoutes.Responses}/collections/{{count:int}}")]
    Task<IReadOnlyCollection<ItemDto>> GetCollectionAsync(int count, CancellationToken cancellationToken = default);

    [NTHttpGet($"{ScenarioRoutes.Responses}/arrays/{{count:int}}")]
    Task<ItemDto[]> GetItemArrayAsync(int count, CancellationToken cancellationToken = default);

    [NTHttpGet($"{ScenarioRoutes.Responses}/sizes")]
    Task<long> GetSizeAsync(CancellationToken cancellationToken = default);

    [NTHttpGet($"{ScenarioRoutes.Responses}/summaries")]
    Task<INTResult<NTItemsProviderResult<SummaryDto.LineDto>>> GetSummaryLinesAsync(NTItemsProviderRequest request, CancellationToken cancellationToken = default);

    // Server-sent events: an IAsyncEnumerable result streams as the server produces it

    [NTHttpGet("/api/v{version:apiVersion}/responses/events/{count:int}")]
    Task<IAsyncEnumerable<ItemDto>> StreamAsync(int count, CancellationToken cancellationToken = default);

    [NTHttpGet("/api/v{version:apiVersion}/responses/events/text")]
    Task<IAsyncEnumerable<string>> StreamTextAsync(CancellationToken cancellationToken = default);

    /// <summary>Streams one item, then waits for cancellation; records "stopped" under the id once the server-side enumeration ends.</summary>
    [NTHttpGet("/api/v{version:apiVersion}/responses/endless/{id}")]
    Task<IAsyncEnumerable<ItemDto>> StreamUntilCancelledAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Streams one item, then throws once the caller signals under the id that the item arrived.</summary>
    [NTHttpGet("/api/v{version:apiVersion}/responses/failing/{id}")]
    Task<IAsyncEnumerable<ItemDto>> StreamThenFailAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Not found for a negative count.</summary>
    [NTHttpGet("/api/v{version:apiVersion}/responses/results/{count:int}")]
    Task<INTResult<IAsyncEnumerable<ItemDto>>> StreamResultAsync(int count, CancellationToken cancellationToken = default);

    /// <summary>Uploads files with a JSON description each, and streams an event per file read.</summary>
    [NTHttpPost("/api/v{version:apiVersion}/responses/uploads/{id}")]
    Task<INTResult<IAsyncEnumerable<ProgressDto>>> UploadWithProgressAsync(int id, IEnumerable<ItemDto> descriptions, [NTFile(ContentType = nameof(contentTypes), FileName = nameof(fileNames))] List<Stream> files,
        List<string> contentTypes, List<string> fileNames, CancellationToken cancellationToken = default);
}