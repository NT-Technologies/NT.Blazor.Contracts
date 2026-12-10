using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Attributes;

public class GetEnabledFeatureAsyncIntegrationTests(ScenarioServer _server) {
    private readonly AttributeScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task EnabledFeature_Answers() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetEnabledFeatureAsync(TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("enabled");
    }
}