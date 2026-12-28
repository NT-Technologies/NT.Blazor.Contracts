using System.Net;
using System.Text;
using System.Text.Json;
using Http = NT.Blazor.Contracts.ContractHttp;

namespace NT.Blazor.Contracts.FuzzTests.ContractHttp;

/// <summary>
///     What a server, or a proxy in front of it, answers. Failures come back in the response: only reading a stream's items can throw, and then a <see cref="JsonException" />.
/// </summary>
internal static class ResponsesFuzzTests {
    private static readonly JsonSerializerOptions _json = Http.WithDefaultResolver(new JsonSerializerOptions(JsonSerializerDefaults.Web));

    /// <summary>
    ///     The first line is the status and the content type (<c>200 application/json</c>), the rest is the body.
    /// </summary>
    public static void Response(ReadOnlySpan<byte> data) {
        var end = data.IndexOf((byte)'\n');
        var head = Encoding.UTF8.GetString(end < 0 ? data : data[..end]).Split(' ', 2);
        var status = int.TryParse(head[0], out var code) && code is >= 200 and <= 599 ? code : 200;
        using var client = new HttpClient(new Answer((HttpStatusCode)status, head.Length > 1 ? head[1] : "", end < 0 ? [] : data[(end + 1)..].ToArray()));

        Check(client, status, Http.SendAsync(client, Request(client), default));
        Check(client, status, Http.SendAsync<string>(client, Request(client), _json, default));
        Check(client, status, Http.SendAsync<Note>(client, Request(client), _json, default));
        Check(client, status, Http.SendAsync<int?>(client, Request(client), _json, default));
        ReadAsync(Http.StreamAsync<Note>(client, Request(client), _json, default)).GetAwaiter().GetResult();
        ReadAsync(Http.StreamAsync<string>(client, Request(client), _json, default)).GetAwaiter().GetResult();
    }

    private static HttpRequestMessage Request(HttpClient client) => Http.Request(client, "GET", "https://example.test/", typeof(Note), "GetAsync");

    private static void Check<T>(HttpClient _, int status, Task<T> sent) where T : IContractResponse {
        using var response = sent.GetAwaiter().GetResult();
        if (response.StatusCode != (HttpStatusCode)status || (status >= 300 && response.Error is not ContractException)) {
            throw new InvalidOperationException($"Status {status} came back as {response.StatusCode} with {response.Error?.GetType().Name ?? "no error"}.");
        }
    }

    private static async Task ReadAsync<T>(Task<IContractResponse<IAsyncEnumerable<T>>> sent) {
        using var response = await sent;
        try {
            await foreach (var _ in response.Content ?? AsyncEnumerable.Empty<T>()) {
            }
        }
        catch (JsonException) {
        }
    }

    private sealed class Answer(HttpStatusCode _status, string _contentType, byte[] _body) : HttpMessageHandler {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
            var content = new ByteArrayContent(_body);
            content.Headers.TryAddWithoutValidation("Content-Type", _contentType);
            return Task.FromResult(new HttpResponseMessage(_status) { Content = content, RequestMessage = request });
        }
    }
}