using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Responses;

public class GetTextAsyncIntegrationTests(ScenarioServer _server) {
    private readonly ResponseScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task Text_IsReadAsIs() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetTextAsync(TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("1.2.3");
    }
}