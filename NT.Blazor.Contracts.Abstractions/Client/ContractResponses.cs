using System.Net;

namespace NT.Blazor.Contracts;

/// <summary>
///     The default conversion from a generated client's response to a contract's return type, used when no [ContractConverters] method matches. Call it from methods you implement yourself: <c> ContractResponses.ContentAsync(_api.GetAsync(id))</c>.
/// </summary>
public static class ContractResponses {

    /// <summary>
    ///     The content on success; otherwise throws (401/403 as <see cref="UnauthorizedAccessException" />).
    /// </summary>
    public static async Task<T> ContentAsync<T>(Task<IContractResponse<T>> response) {
        var result = await response.ConfigureAwait(false);
        if (!result.IsSuccessful) {
            result.Dispose();
            throw ToException(result);
        }
        // Content that reads the response as it's used (a Stream, or ContractHttp.StreamAsync's IAsyncEnumerable, which is IAsyncDisposable) still needs it; the caller owns it
        if (result.Content is not (IDisposable or IAsyncDisposable)) {
            result.Dispose();
        }

        return result.Content!;
    }

    /// <summary>
    ///     Completes on success; otherwise throws (401/403 as <see cref="UnauthorizedAccessException" />).
    /// </summary>
    public static async Task EnsureSuccessAsync(Task<IContractResponse> response) {
        using var result = await response.ConfigureAwait(false);
        if (!result.IsSuccessful) {
            throw ToException(result);
        }
    }

    /// <summary>
    ///     401/403 become <see cref="UnauthorizedAccessException" />, the exception the server's authorization decorator throws, so components catch one type in every render mode. Anything else is
    ///     the response's own <see cref="IContractResponse.Error" />.
    /// </summary>
    public static Exception ToException(IContractResponse response) => response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
            ? new UnauthorizedAccessException(response.Error?.Message, response.Error)
            : response.Error ?? new InvalidOperationException("The call succeeded.");
}