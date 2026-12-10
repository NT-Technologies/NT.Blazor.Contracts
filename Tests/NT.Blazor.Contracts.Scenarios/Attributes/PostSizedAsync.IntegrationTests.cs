using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Attributes;

public class PostSizedAsyncIntegrationTests(ScenarioServer _server) {
    private readonly AttributeScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task BodyUnderTheLimit_Answers() {
        // Arrange
        var text = new string('a', 32);

        // Act
        var result = await _client.PostSizedAsync(text, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be(32);
    }

    [Fact]
    public void Endpoint_CarriesTheLimitKestrelEnforces() {
        // Arrange: TestServer has no request body limit to enforce, so the endpoint's metadata is what Kestrel would read
        var endpoint = _server.Endpoints.OfType<RouteEndpoint>().Single(e => e.RoutePattern.RawText!.EndsWith("/attributes/sized", StringComparison.Ordinal));

        // Act
        var limit = endpoint.Metadata.GetMetadata<IRequestSizeLimitMetadata>()?.MaxRequestBodySize;

        // Assert
        limit.Should().Be(64);
    }
}