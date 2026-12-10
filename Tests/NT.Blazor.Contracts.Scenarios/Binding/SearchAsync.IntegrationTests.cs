using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class SearchAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task QueryObject_BindsSettablePropertiesWithAsParameters() {
        // Arrange
        var query = new SearchQuery { Text = "find me", Page = 2, Ids = [4, 5] };

        // Act
        var result = await _client.SearchAsync(query, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("find me|2|[4,5]");
    }
}