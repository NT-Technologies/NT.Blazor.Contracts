using System.Net;

namespace NT.Blazor.Contracts;

/// <inheritdoc cref="IContractResponse" />
public class ContractResponse(HttpResponseMessage? response, Exception? error) : IContractResponse {
    public Exception? Error { get; } = error;
    public bool IsSuccessful => Error is null;
    public HttpResponseMessage? Response { get; } = response;

    public HttpStatusCode? StatusCode => Response?.StatusCode;

    public void Dispose() => Response?.Dispose();
}

public sealed class ContractResponse<T>(HttpResponseMessage? response, T? content, Exception? error) : ContractResponse(response, error), IContractResponse<T> {
    public T? Content { get; } = content;
}