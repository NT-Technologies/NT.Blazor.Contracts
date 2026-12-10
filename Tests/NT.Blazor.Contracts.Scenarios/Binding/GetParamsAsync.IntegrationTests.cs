using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class GetParamsAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task ParamsValues_BindsARepeatedKey() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetParamsAsync(TestContext.Current.CancellationToken, "x", "y");

        // Assert
        result.Should().Be("[x,y]");
    }
}