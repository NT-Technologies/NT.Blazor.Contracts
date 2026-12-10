using NT.Blazor.Contracts.Scenarios.Dtos;
using NTComponents.Virtualization;
using NTResult;
using SystemTextJsonPatch;
using TnTResult;

namespace NT.Blazor.Contracts.Scenarios.Contracts;

/// <summary>
///     Where each kind of parameter goes on the wire: route values, query values and objects, headers, JSON bodies and multipart files. Most methods echo what the server bound.
/// </summary>
[NTAuthorize, NTApiVersion(1.0)]
public interface IBindingScenarios {

    // Routes: a literal segment beats {id}, and {id:int} beats {id} for numbers

    [NTHttpGet("/api/v{version:apiVersion}/binding/routes/{id}")]
    Task<string> GetByStringAsync(string id, CancellationToken cancellationToken = default);

    [NTHttpGet("/api/v{version:apiVersion}/binding/routes/literal")]
    Task<string> GetLiteralAsync(CancellationToken cancellationToken = default);

    [NTHttpGet("/api/v{version:apiVersion}/binding/routes/{id:int}")]
    Task<string> GetByIntAsync(int id, CancellationToken cancellationToken = default);

    [NTHttpDelete("/api/v{version:apiVersion}/binding/routes/{id:int}/children/{childId:int}/{category}")]
    Task<INTResult> DeleteChildAsync(int id, int childId, Category category, CancellationToken cancellationToken = default);

    [NTHttpPost("/api/v{version:apiVersion}/binding/routes/{id}/actions")]
    Task<ITnTResult> PostWithoutBodyAsync(string id, CancellationToken cancellationToken = default);

    // Query values: scalars, nullable scalars, collections and params

    [NTHttpGet("/api/v{version:apiVersion}/binding/query/scalars")]
    Task<string> GetScalarsAsync(string? text = null, Category? category = null, bool? flag = null, DateOnly? date = null, DateTimeOffset? time = null, StatusFlags? flags = null, bool include = false, CancellationToken cancellationToken = default);

    [NTHttpGet("/api/v{version:apiVersion}/binding/query/array")]
    Task<string> GetArrayAsync(string[]? values = null, CancellationToken cancellationToken = default);

    [NTHttpGet("/api/v{version:apiVersion}/binding/query/set")]
    Task<string> GetSetAsync(HashSet<int> values, CancellationToken cancellationToken = default);

    [NTHttpGet("/api/v{version:apiVersion}/binding/query/params")]
    Task<string> GetParamsAsync(CancellationToken cancellationToken = default, params string[] values);

    /// <summary>A POST with only simple values sends them all in the query string, with no body.</summary>
    [NTHttpPost("/api/v{version:apiVersion}/binding/query/{id}")]
    Task<string> PostQueryAsync(int id, Category category, StatusFlags flags, IEnumerable<int> ids, CancellationToken cancellationToken = default);

    // Query objects: [AsParameters], and types that bind themselves with BindAsync

    [NTHttpGet("/api/v{version:apiVersion}/binding/objects/search")]
    Task<string> SearchAsync(SearchQuery query, CancellationToken cancellationToken = default);

    [NTHttpGet("/api/v{version:apiVersion}/binding/objects/tnt-page")]
    Task<string> GetTnTPageAsync(TnTItemsProviderRequest request, string? filter = null, IEnumerable<string>? exclude = null, CancellationToken cancellationToken = default);

    [NTHttpGet("/api/v{version:apiVersion}/binding/objects/nt-page")]
    Task<string> GetNTPageAsync(NTItemsProviderRequest request, string? filter = null, CancellationToken cancellationToken = default);

    [NTHttpGet("/api/v{version:apiVersion}/binding/objects/report")]
    Task<string> GetReportAsync(NTItemsProviderRequest request, ReportFilter filter, CancellationToken cancellationToken = default);

    /// <summary>An overload, named apart for the endpoint.</summary>
    [NTHttpGet("/api/v{version:apiVersion}/binding/objects/report/export"), System.ComponentModel.DisplayName("Export report")]
    Task<ITnTResult<TnTFileDownload>> GetReportAsync(ReportFilter filter, CancellationToken cancellationToken = default);

    // Bodies: nested and polymorphic JSON, collections, JSON Patch, HTTP QUERY, beside headers and query values

    [NTHttpPost("/api/v{version:apiVersion}/binding/bodies/nested")]
    Task<string> PostNestedAsync(NestedDto dto, CancellationToken cancellationToken = default);

    [NTHttpQuery("/api/v{version:apiVersion}/binding/bodies/nested")]
    Task<string> QueryNestedAsync(NestedDto dto, CancellationToken cancellationToken = default);

    [NTHttpPost("/api/v{version:apiVersion}/binding/bodies/shapes")]
    Task<INTResult<ItemDto>> PostShapeAsync(ShapeDto shape, CancellationToken cancellationToken = default);

    [NTHttpPut("/api/v{version:apiVersion}/binding/bodies/shapes/{id}")]
    Task<string> PutShapeAsync(int id, ShapeDto shape, [NTHeader("X-Token")] string? token = null, bool overwrite = false, CancellationToken cancellationToken = default);

    [NTHttpPut("/api/v{version:apiVersion}/binding/bodies/lists/{id}")]
    Task<string> PutListAsync(int id, List<ItemDto> items, CancellationToken cancellationToken = default);

    [NTHttpPut("/api/v{version:apiVersion}/binding/bodies/enumerables/{id}")]
    Task<ITnTResult> PutEnumerableAsync(int id, IEnumerable<ItemDto> items, CancellationToken cancellationToken = default);

    [NTHttpPatch("/api/v{version:apiVersion}/binding/bodies/patches/{id}")]
    Task<string> PatchAsync(string id, JsonPatchDocument<PatchDto> patch, CancellationToken cancellationToken = default);

    [NTHttpPatch("/api/v{version:apiVersion}/binding/bodies/patches/{id:int}"), NTHeaders("Content-Type: application/json-patch+json")]
    Task<string> PatchWithContentTypeAsync(int id, JsonPatchDocument<PatchDto> patch, CancellationToken cancellationToken = default);

    // Values beyond int and string, on routes built from constants: Guid routes; Guid, unsigned, long and decimal query values; enum and string collections; a JSON string body

    [NTHttpGet($"{ScenarioRoutes.Binding}/routes/guids/{{id:guid}}")]
    Task<string> GetByGuidAsync(Guid id, Guid? owner = null, uint version = 0, long? size = null, decimal? price = null, CancellationToken cancellationToken = default);

    [NTHttpGet($"{ScenarioRoutes.Binding}/query/enums")]
    Task<string> GetEnumsAsync(IReadOnlyList<Category>? categories = null, [NTAliasAs("Tag")] IEnumerable<Category>? tagged = null, HashSet<string>? names = null, CancellationToken cancellationToken = default);

    [NTHttpPost($"{ScenarioRoutes.Binding}/bodies/text")]
    Task<string> PostTextAsync([NTBody] string text, CancellationToken cancellationToken = default);

    [NTHttpPatch($"{ScenarioRoutes.Binding}/bodies/patches/guids/{{id:guid}}")]
    Task<string> PatchWithTokenAsync(Guid id, JsonPatchDocument<PatchDto> patch, Guid? token = null, CancellationToken cancellationToken = default);

    // Multipart: Stream parameters make the request a form, with [NTFile] naming their content type and file name; simple values go as form fields, complex ones as JSON fields, and [NTQuery] keeps one in the URL

    [NTHttpPost("/api/v{version:apiVersion}/binding/uploads/{id}")]
    Task<ITnTResult<ItemDto>> UploadAsync(int id, [NTFile(ContentType = nameof(contentType), FileName = nameof(fileName))] Stream file, string contentType, string fileName, CancellationToken cancellationToken = default);

    [NTHttpPut("/api/v{version:apiVersion}/binding/uploads/{id}")]
    Task<string> UploadManyAsync(int id, [NTFile(ContentType = nameof(contentTypes), FileName = nameof(fileNames))] IReadOnlyList<Stream> files, IReadOnlyList<string> contentTypes, IReadOnlyList<string> fileNames,
        IEnumerable<ItemDto> descriptions, NestedDto? extra = null, [NTFile(ContentType = nameof(coverType), FileName = nameof(coverName))] Stream? cover = null, string? coverType = null, string? coverName = null,
        string? note = null, CancellationToken cancellationToken = default);

    [NTHttpPost($"{ScenarioRoutes.Binding}/uploads/fields")]
    Task<string> UploadWithFieldsAsync([NTFile(ContentType = nameof(contentType), FileName = nameof(fileName))] Stream file, string contentType, string fileName, string note, decimal price, DateTimeOffset at,
        IReadOnlyList<int> ranks, Guid? owner = null, [NTQuery] int page = 1, CancellationToken cancellationToken = default);
}