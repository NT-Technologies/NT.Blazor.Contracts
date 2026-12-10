using System.Net;
using System.Text;

namespace NT.Blazor.Contracts.Tests.ClientGeneration;

/// <summary>
///     Answers every request with a fixed JSON body and remembers the requests it received.
/// </summary>
internal sealed class RecordingHandler(string _json = "null") : HttpMessageHandler {
    public List<HttpRequestMessage> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
        Requests.Add(request);
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(_json, Encoding.UTF8, "application/json") });
    }
}