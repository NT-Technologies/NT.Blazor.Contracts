using NT.Blazor.Contracts.Scenarios.Contracts;
using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;
using NTComponents;
using NTComponents.Virtualization;
using NTResult;
using NTResult.Exceptions;
using System.Runtime.CompilerServices;
using System.Text;
using TnTResult;
using NTR = NTResult.NTResult;
using TnT = TnTResult.TnTResult;

namespace NT.Blazor.Contracts.Scenarios.Responses;

/// <summary>
///     Returns each response shape; DeleteAsync records its call in <see cref="ScenarioLog" />.
/// </summary>
[GenerateEndpoints]
public class ResponseScenarios(ScenarioLog _log) : IResponseScenarios {

    public Task<INTResult> DeleteAsync(string id, CancellationToken cancellationToken = default) {
        _log.Record(id, "deleted");
        return Task.FromResult(NTR.Successful);
    }

    public Task<ITnTResult<TnTFileDownload>> GetFileAsync(HashSet<int> ids, CancellationToken cancellationToken = default) =>
        Task.FromResult(TnT.Success(new TnTFileDownload { Filename = "items.txt", ContentType = "text/plain", Contents = Encoding.UTF8.GetBytes(Echo.Of(ids.Order())) }));

    public Task<ItemDto[]> GetItemArrayAsync(int count, CancellationToken cancellationToken = default) => Task.FromResult(Enumerable.Range(1, count).Select(Item).ToArray());

    public Task<IReadOnlyCollection<ItemDto>> GetCollectionAsync(int count, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyCollection<ItemDto>>([.. Enumerable.Range(1, count).Select(Item)]);

    /// <summary>2^53 + 1: a double can't hold it, so a lossy round trip shows.</summary>
    public Task<long> GetSizeAsync(CancellationToken cancellationToken = default) => Task.FromResult(9_007_199_254_740_993L);

    public Task<INTResult<NTItemsProviderResult<SummaryDto.LineDto>>> GetSummaryLinesAsync(NTItemsProviderRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(NTR.Success(new NTItemsProviderResult<SummaryDto.LineDto>([.. Enumerable.Range(request.StartIndex, request.Count ?? 2).Select(i => new SummaryDto.LineDto(i, i * 1.25m))], 50)));

    public Task<INTResult<IReadOnlyList<ItemDto>>> GetListAsync(int count, CancellationToken cancellationToken = default) =>
        Task.FromResult(NTR.Success<IReadOnlyList<ItemDto>>([.. Enumerable.Range(1, count).Select(Item)]));

    public Task<NestedDto> GetNestedAsync(string id, CancellationToken cancellationToken = default) =>
        Task.FromResult(new NestedDto(id, "nested") { Numbers = [1, 2], Groups = new Dictionary<int, IEnumerable<ItemDto>> { [7] = [Item(1), Item(2)] } });

    public Task<ItemDto?> GetOptionalAsync(int id, CancellationToken cancellationToken = default) => Task.FromResult(id == 0 ? null : Item(id));

    public Task<ITnTResult<TnTItemsProviderResult<ItemDto>>> GetPageAsync(TnTItemsProviderRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(TnT.Success(new TnTItemsProviderResult<ItemDto>([.. Enumerable.Range(request.StartIndex, request.Count ?? 10).Select(Item)], 100)));

    public Task<INTResult<ShapeDto?>> GetShapeAsync(int id, CancellationToken cancellationToken = default) =>
        Task.FromResult(NTR.Success<ShapeDto?>(id == 0 ? null : id % 2 == 1 ? new CircleDto("circle", id) : new SquareDto("square", id)));

    public Task<INTResult<NTFileDownload>> GetStreamAsync(int id, CancellationToken cancellationToken = default) =>
        Task.FromResult(id == 404 ? NTR.Failure<NTFileDownload>(new NotFoundException("No such file."))
            : NTR.Success(new NTFileDownload { Filename = $"{id}.bin", ContentType = "application/octet-stream", Contents = new byte[] { 1, 2, (byte)id } }));

    public Task<string> GetTextAsync(CancellationToken cancellationToken = default) => Task.FromResult("1.2.3");

    public Task<IAsyncEnumerable<ItemDto>> StreamAsync(int count, CancellationToken cancellationToken = default) => Task.FromResult(Items(count, cancellationToken));

    public Task<INTResult<IAsyncEnumerable<ItemDto>>> StreamResultAsync(int count, CancellationToken cancellationToken = default) =>
        Task.FromResult(count < 0 ? NTR.Failure<IAsyncEnumerable<ItemDto>>(new NotFoundException("No such stream.")) : NTR.Success(Items(count, cancellationToken)));

    public Task<IAsyncEnumerable<ItemDto>> StreamThenFailAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult(Failing(id, cancellationToken));

    public Task<IAsyncEnumerable<ItemDto>> StreamUntilCancelledAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult(Endless(id, cancellationToken));

    public Task<IAsyncEnumerable<string>> StreamTextAsync(CancellationToken cancellationToken = default) => Task.FromResult(Lines());

    public Task<INTResult<IAsyncEnumerable<ProgressDto>>> UploadWithProgressAsync(int id, IEnumerable<ItemDto> descriptions, List<Stream> files, List<string> contentTypes, List<string> fileNames,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(NTR.Success(Progress([.. descriptions], files, fileNames, cancellationToken)));

    private static ItemDto Item(int id) => new(id, $"item {id}");

    private static async IAsyncEnumerable<ItemDto> Items(int count, [EnumeratorCancellation] CancellationToken cancellationToken = default) {
        for (var i = 1; i <= count; i++) {
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            yield return Item(i);
        }
    }

    private async IAsyncEnumerable<ItemDto> Endless(string id, [EnumeratorCancellation] CancellationToken cancellationToken = default) {
        try {
            yield return Item(1);
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
        finally {
            _log.Record(id, "stopped");
        }
    }

    // Throwing before the caller reads the item would abort the response under it: TestServer drops what the client hasn't read yet
    private async IAsyncEnumerable<ItemDto> Failing(string id, [EnumeratorCancellation] CancellationToken cancellationToken = default) {
        yield return Item(1);
        await _log.WaitAsync(id, cancellationToken);
        throw new InvalidOperationException("Stream failed.");
    }

    private static async IAsyncEnumerable<string> Lines() {
        await Task.Yield();
        yield return "plain text";
        yield return "two\nlines";
    }

    private static async IAsyncEnumerable<ProgressDto> Progress(List<ItemDto> descriptions, List<Stream> files, List<string> fileNames, [EnumeratorCancellation] CancellationToken cancellationToken = default) {
        for (var i = 0; i < files.Count; i++) {
            using var buffer = new MemoryStream();
            await files[i].CopyToAsync(buffer, cancellationToken);
            yield return new ProgressDto(i, $"{descriptions[i].Name}:{fileNames[i]}", buffer.Length);
        }
    }
}