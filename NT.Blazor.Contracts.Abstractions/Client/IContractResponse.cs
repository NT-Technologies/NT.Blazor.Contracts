using System.Net;

namespace NT.Blazor.Contracts;

/// <summary>
///     The outcome of a generated client's HTTP call. Disposing it disposes the HTTP response.
/// </summary>
public interface IContractResponse : IDisposable {

    /// <summary>
    ///     Why the call failed: a <see cref="ContractException" /> for an unsuccessful status code, the <see cref="HttpRequestException" /> (or timeout) when no response arrived, or the exception
    ///     that stopped the body from being read.
    /// </summary>
    Exception? Error { get; }

    /// <summary>
    ///     A success status code, and a readable body.
    /// </summary>
    bool IsSuccessful { get; }

    /// <summary>
    ///     Null when no response arrived (see <see cref="Error" />).
    /// </summary>
    HttpResponseMessage? Response { get; }

    /// <summary>
    ///     Null when no response arrived.
    /// </summary>
    HttpStatusCode? StatusCode { get; }
}

public interface IContractResponse<out T> : IContractResponse {

    /// <summary>
    ///     The body on success; default otherwise, and for 204 No Content.
    /// </summary>
    T? Content { get; }
}