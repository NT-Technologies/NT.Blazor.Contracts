using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class GetLiteralAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task LiteralSegment_WinsOverThePlaceholder() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetLiteralAsync(TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("literal");
    }
}