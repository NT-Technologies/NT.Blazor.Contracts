using NTResult;
using System.Net;
using TnTResult;

namespace NT.Blazor.Contracts.Scenarios.Results;

/// <summary>
///     Client converters from a contract response to both result families (NTResult and TnTResult), registered with [ContractConverters]. 401/403/404 become the exceptions the results use; a file download is
///     read from the body and its Content-Disposition.
/// </summary>
public static class ContractResults {

    public static async Task<INTResult<T>> ToNTResultAsync<T>(Task<IContractResponse<T>> response) {
        using var result = await response.ConfigureAwait(false);
        return result.IsSuccessful ? NTResult.NTResult.Success(result.Content!) : NTResult.NTResult.Failure<T>(ToError(result));
    }

    public static async Task<INTResult> ToNTResultAsync(Task<IContractResponse> response) {
        using var result = await response.ConfigureAwait(false);
        return result.IsSuccessful ? NTResult.NTResult.Successful : NTResult.NTResult.Failure(ToError(result));
    }

    /// <summary>
    ///     A stream owns its response until it's enumerated, so only a failure is disposed here.
    /// </summary>
    public static async Task<INTResult<IAsyncEnumerable<T>>> ToNTStreamAsync<T>(Task<IContractResponse<IAsyncEnumerable<T>>> response) {
        var result = await response.ConfigureAwait(false);
        if (result.IsSuccessful) {
            return NTResult.NTResult.Success(result.Content!);
        }

        using (result) {
            return NTResult.NTResult.Failure<IAsyncEnumerable<T>>(ToError(result));
        }
    }

    public static async Task<INTResult<NTFileDownload>> ToNTFileAsync(Task<IContractResponse<Stream>> response) {
        using var result = await response.ConfigureAwait(false);
        if (!result.IsSuccessful) {
            return NTResult.NTResult.Failure<NTFileDownload>(ToError(result));
        }

        var (name, type, bytes) = await ReadFileAsync(result).ConfigureAwait(false);
        return NTResult.NTResult.Success(new NTFileDownload { Filename = name, ContentType = type, Contents = bytes });
    }

    public static async Task<ITnTResult<T>> ToTnTResultAsync<T>(Task<IContractResponse<T>> response) {
        using var result = await response.ConfigureAwait(false);
        return result.IsSuccessful ? TnTResult.TnTResult.Success(result.Content!) : TnTResult.TnTResult.Failure<T>(ToError(result));
    }

    public static async Task<ITnTResult> ToTnTResultAsync(Task<IContractResponse> response) {
        using var result = await response.ConfigureAwait(false);
        return result.IsSuccessful ? TnTResult.TnTResult.Successful : TnTResult.TnTResult.Failure(ToError(result));
    }

    public static async Task<ITnTResult<TnTFileDownload>> ToTnTFileAsync(Task<IContractResponse<Stream>> response) {
        using var result = await response.ConfigureAwait(false);
        if (!result.IsSuccessful) {
            return TnTResult.TnTResult.Failure<TnTFileDownload>(ToError(result));
        }

        var (name, type, bytes) = await ReadFileAsync(result).ConfigureAwait(false);
        return TnTResult.TnTResult.Success(new TnTFileDownload { Filename = name, ContentType = type, Contents = bytes });
    }

    /// <summary>
    ///     Buffers the body, since disposing the response closes its stream.
    /// </summary>
    private static async Task<(string Name, string Type, byte[] Bytes)> ReadFileAsync(IContractResponse<Stream> result) {
        var headers = result.Response!.Content.Headers;
        using var buffer = new MemoryStream();
        await result.Content!.CopyToAsync(buffer).ConfigureAwait(false);
        return (headers.ContentDisposition?.FileNameStar ?? headers.ContentDisposition?.FileName?.Trim('"') ?? "", headers.ContentType?.ToString() ?? "", buffer.ToArray());
    }

    private static Exception ToError(IContractResponse result) => result.StatusCode switch {
        HttpStatusCode.Unauthorized => new UnauthorizedAccessException(result.Error?.Message),
        HttpStatusCode.Forbidden => new NTResult.Exceptions.ForbiddenException(result.Error?.Message),
        HttpStatusCode.NotFound => new NTResult.Exceptions.NotFoundException(result.Error?.Message),
        _ => result.Error!,
    };
}