using NT.Blazor.Contracts.Scenarios.Contracts;
using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;
using NTComponents;
using NTComponents.Virtualization;
using NTResult;
using System.Globalization;
using System.Text;
using SystemTextJsonPatch;
using TnTResult;
using NTR = NTResult.NTResult;
using TnT = TnTResult.TnTResult;

namespace NT.Blazor.Contracts.Scenarios.Binding;

/// <summary>
///     Echoes what each endpoint bound; methods without a value record it in <see cref="ScenarioLog" />.
/// </summary>
[GenerateEndpoints]
public class BindingScenarios(ScenarioLog _log) : IBindingScenarios {

    public Task<INTResult> DeleteChildAsync(int id, int childId, Category category, CancellationToken cancellationToken = default) {
        _log.Record(id, Echo.Of(childId, category));
        return Task.FromResult(NTR.Successful);
    }

    public Task<string> GetArrayAsync(string[]? values = null, CancellationToken cancellationToken = default) => Task.FromResult(Echo.Of((object?)values));

    public Task<string> GetByGuidAsync(Guid id, Guid? owner = null, uint version = 0, long? size = null, decimal? price = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(Echo.Of(id, owner, version, size, price));

    public Task<string> GetEnumsAsync(IReadOnlyList<Category>? categories = null, IEnumerable<Category>? tagged = null, HashSet<string>? names = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(Echo.Of(categories, tagged, names?.Order()));

    public Task<string> GetByIntAsync(int id, CancellationToken cancellationToken = default) => Task.FromResult(Echo.Of("int", id));

    public Task<string> GetByStringAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult(Echo.Of("string", id));

    public Task<string> GetLiteralAsync(CancellationToken cancellationToken = default) => Task.FromResult("literal");

    public Task<string> GetNTPageAsync(NTItemsProviderRequest request, string? filter = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(Echo.Of(request.StartIndex, request.Count, Sorts(request.SortOnProperties), filter));

    public Task<string> GetParamsAsync(CancellationToken cancellationToken = default, params string[] values) => Task.FromResult(Echo.Of((object)values));

    public Task<string> GetReportAsync(NTItemsProviderRequest request, ReportFilter filter, CancellationToken cancellationToken = default) =>
        Task.FromResult(Echo.Of(request.StartIndex, request.Count, filter.StartDate, filter.EndDate, filter.GroupIds, filter.IncludeArchived, filter.OwnerId, filter.Tags));

    public Task<ITnTResult<TnTFileDownload>> GetReportAsync(ReportFilter filter, CancellationToken cancellationToken = default) =>
        Task.FromResult(TnT.Success(new TnTFileDownload { Filename = "report.csv", ContentType = "text/csv", Contents = Encoding.UTF8.GetBytes(Echo.Of(filter.StartDate, filter.EndDate, filter.GroupIds)) }));

    public Task<string> GetScalarsAsync(string? text = null, Category? category = null, bool? flag = null, DateOnly? date = null, DateTimeOffset? time = null, StatusFlags? flags = null, bool include = false, CancellationToken cancellationToken = default) =>
        Task.FromResult(Echo.Of(text, category, flag, date, time, flags, include));

    public Task<string> GetSetAsync(HashSet<int> values, CancellationToken cancellationToken = default) => Task.FromResult(Echo.Of(values.Order()));

    public Task<string> GetTnTPageAsync(TnTItemsProviderRequest request, string? filter = null, IEnumerable<string>? exclude = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(Echo.Of(request.StartIndex, request.Count, Sorts(request.SortOnProperties), filter, exclude));

    public Task<string> PatchAsync(string id, JsonPatchDocument<PatchDto> patch, CancellationToken cancellationToken = default) => Task.FromResult(Patched(id, patch));

    public Task<string> PatchWithTokenAsync(Guid id, JsonPatchDocument<PatchDto> patch, Guid? token = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(Echo.Of(Patched(id, patch), token));

    public Task<string> PostTextAsync(string text, CancellationToken cancellationToken = default) => Task.FromResult(Echo.Of("text", text));

    public Task<string> PatchWithContentTypeAsync(int id, JsonPatchDocument<PatchDto> patch, CancellationToken cancellationToken = default) => Task.FromResult(Patched(id, patch));

    public Task<string> PostNestedAsync(NestedDto dto, CancellationToken cancellationToken = default) => Task.FromResult(Nested(dto));

    public Task<string> PostQueryAsync(int id, Category category, StatusFlags flags, IEnumerable<int> ids, CancellationToken cancellationToken = default) => Task.FromResult(Echo.Of(id, category, flags, ids));

    public Task<INTResult<ItemDto>> PostShapeAsync(ShapeDto shape, CancellationToken cancellationToken = default) => Task.FromResult(NTR.Success(new ItemDto(shape is CircleDto ? 1 : 2, Describe(shape))));

    public Task<ITnTResult> PostWithoutBodyAsync(string id, CancellationToken cancellationToken = default) {
        _log.Record(id, "posted");
        return Task.FromResult(TnT.Successful);
    }

    public Task<ITnTResult> PutEnumerableAsync(int id, IEnumerable<ItemDto> items, CancellationToken cancellationToken = default) {
        _log.Record(id, Echo.Of(items.Select(i => i.Name)));
        return Task.FromResult(TnT.Successful);
    }

    public Task<string> PutListAsync(int id, List<ItemDto> items, CancellationToken cancellationToken = default) => Task.FromResult(Echo.Of(id, items.Select(i => i.Name)));

    public Task<string> PutShapeAsync(int id, ShapeDto shape, string? token = null, bool overwrite = false, CancellationToken cancellationToken = default) =>
        Task.FromResult(Echo.Of(id, Describe(shape), token, overwrite));

    public Task<string> QueryNestedAsync(NestedDto dto, CancellationToken cancellationToken = default) => Task.FromResult(Nested(dto));

    public Task<string> SearchAsync(SearchQuery query, CancellationToken cancellationToken = default) => Task.FromResult(Echo.Of(query.Text, query.Page, query.Ids));

    public async Task<ITnTResult<ItemDto>> UploadAsync(int id, Stream file, string contentType, string fileName, CancellationToken cancellationToken = default) =>
        TnT.Success(new ItemDto(id, Echo.Of(fileName, contentType, await ReadAsync(file, cancellationToken))));

    public async Task<string> UploadManyAsync(int id, IReadOnlyList<Stream> files, IReadOnlyList<string> contentTypes, IReadOnlyList<string> fileNames, IEnumerable<ItemDto> descriptions, NestedDto? extra = null,
        Stream? cover = null, string? coverType = null, string? coverName = null, string? note = null, CancellationToken cancellationToken = default) {
        var contents = new List<string>();
        for (var i = 0; i < files.Count; i++) {
            contents.Add($"{fileNames[i]}:{contentTypes[i]}:{await ReadAsync(files[i], cancellationToken)}");
        }

        return Echo.Of(id, contents, descriptions.Select(d => d.Name), extra?.Name, coverName, coverType, cover is null ? null : await ReadAsync(cover, cancellationToken), note);
    }

    public async Task<string> UploadWithFieldsAsync(Stream file, string contentType, string fileName, string note, decimal price, DateTimeOffset at, IReadOnlyList<int> ranks, Guid? owner = null, int page = 1,
        CancellationToken cancellationToken = default) =>
        Echo.Of(fileName, await ReadAsync(file, cancellationToken), note, price, at, ranks, owner, page);

    private static string Describe(ShapeDto shape) => shape switch {
        CircleDto circle => $"circle {circle.Label} {circle.Radius.ToString(CultureInfo.InvariantCulture)}",
        SquareDto square => $"square {square.Label} {square.Side}",
        _ => "unknown",
    };

    private static string Nested(NestedDto dto) =>
        Echo.Of(dto.Id, dto.Name, dto.Numbers, dto.Groups?.OrderBy(g => g.Key).Select(g => g.Key + "=" + string.Join("+", g.Value.Select(i => i.Name))));

    private static string Patched(object id, JsonPatchDocument<PatchDto> patch) {
        var dto = new PatchDto();
        patch.ApplyTo(dto);
        return Echo.Of(id, dto.Enabled, dto.Text, dto.Tags);
    }

    private static async Task<string> ReadAsync(Stream file, CancellationToken cancellationToken) {
        using var reader = new StreamReader(file);
        return await reader.ReadToEndAsync(cancellationToken);
    }

    private static IEnumerable<string> Sorts(IEnumerable<KeyValuePair<string, SortDirection>> sorts) => sorts.Select(s => $"{s.Key}:{s.Value}");
}