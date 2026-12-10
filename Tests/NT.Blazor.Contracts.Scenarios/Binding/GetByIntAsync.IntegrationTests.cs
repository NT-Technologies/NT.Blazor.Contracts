using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class GetByIntAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task Number_MatchesTheIntConstraintOverThePlainPlaceholder() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetByIntAsync(42, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("int|42");
    }
}