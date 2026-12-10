using NT.Blazor.Contracts.Scenarios.Infrastructure;
using System.Net.Http.Json;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class PostTextAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task Text_BindsFromTheBodyUnchanged() {
        // Arrange: quotes, a line break and non-ASCII text survive only as a JSON string
        const string text = "say \"hi\"\nnext line é";

        // Act
        var result = await _client.PostTextAsync(text, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("text|" + text);
    }

    [Fact]
    public async Task JsonStringBody_BindsTheString() {
        // Arrange
        using var http = _server.Client("user");

        // Act
        using var response = await http.PostAsJsonAsync("/api/v1.0/binding/bodies/text", "raw", TestContext.Current.CancellationToken);

        // Assert
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Be("text|raw");
    }
}