using System.Net;

namespace NT.Blazor.Contracts;

/// <summary>
///     A generated client's call got a response with an unsuccessful status code.
/// </summary>
public sealed class ContractException(HttpMethod method, Uri? uri, HttpStatusCode statusCode, string? reasonPhrase, string? content)
    : Exception($"{method} {uri} returned {(int)statusCode} ({reasonPhrase ?? statusCode.ToString()}).") {

    /// <summary>
    ///     The response body, e.g. <c>application/problem+json</c>; null when empty.
    /// </summary>
    public string? Content { get; } = content;

    public HttpMethod Method { get; } = method;

    public string? ReasonPhrase { get; } = reasonPhrase;
    public HttpStatusCode StatusCode { get; } = statusCode;
    public Uri? Uri { get; } = uri;

    public static async Task<ContractException> CreateAsync(HttpResponseMessage response, CancellationToken cancellationToken = default) {
        string content;
        try {
            content = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException) {
            // The status is the failure; a body that breaks off mid-read doesn't change it
            content = "";
        }

        var request = response.RequestMessage;
        return new ContractException(request?.Method ?? HttpMethod.Get, request?.RequestUri, response.StatusCode, response.ReasonPhrase, content.Length == 0 ? null : content);
    }
}