using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class PostQueryAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task SimpleValuesOnly_SendsThemInTheQueryString() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.PostQueryAsync(5, Category.First, StatusFlags.B, [1, 2], TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("5|First|B|[1,2]");
    }
}