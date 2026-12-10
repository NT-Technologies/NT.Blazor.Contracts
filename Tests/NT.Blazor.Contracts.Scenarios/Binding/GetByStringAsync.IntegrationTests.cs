using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class GetByStringAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task WithReservedCharacters_BindsTheEscapedRouteValue() {
        // Arrange
        var id = "a b&c?d#e";

        // Act
        var result = await _client.GetByStringAsync(id, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("string|a b&c?d#e");
    }
}