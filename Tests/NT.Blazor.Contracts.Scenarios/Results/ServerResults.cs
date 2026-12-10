using Microsoft.AspNetCore.Http;
using NTResult;
using NTResult.AspNetCore.Http.Ext;

namespace NT.Blazor.Contracts.Scenarios.Results;

/// <summary>
///     A server converter for streamed results, registered with [ContractConverters]: more specific than NTResult's own ToIResultAsync, so it wins for INTResult&lt;IAsyncEnumerable&lt;T&gt;&gt;.
/// </summary>
public static class ServerResults {

    /// <summary>
    ///     Server-sent events on success; otherwise the failure as NTResult maps it (404, 403...).
    /// </summary>
    public static async Task<IResult> ToServerSentEventsAsync<T>(Task<INTResult<IAsyncEnumerable<T>>> task) {
        var result = await task.ConfigureAwait(false);
        return result.IsSuccessful ? TypedResults.ServerSentEvents(result.Value) : result.ToIResult();
    }
}