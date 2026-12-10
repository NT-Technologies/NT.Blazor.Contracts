using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class GetSetAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task Set_BindsEveryValue() {
        // Arrange
        HashSet<int> values = [3, 1, 2];

        // Act
        var result = await _client.GetSetAsync(values, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("[1,2,3]");
    }
}