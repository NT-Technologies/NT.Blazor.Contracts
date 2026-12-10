using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class PutListAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task ListBody_BindsEveryItem() {
        // Arrange
        List<ItemDto> items = [new(1, "a"), new(2, "b")];

        // Act
        var result = await _client.PutListAsync(4, items, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("4|[a,b]");
    }
}