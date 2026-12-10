using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Responses;

public class GetItemArrayAsyncIntegrationTests(ScenarioServer _server) {
    private readonly ResponseScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task Count_ReturnsThatManyItems() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetItemArrayAsync(3, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Equal(new ItemDto(1, "item 1"), new ItemDto(2, "item 2"), new ItemDto(3, "item 3"));
    }

    [Fact]
    public async Task Zero_ReturnsAnEmptyArray() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetItemArrayAsync(0, TestContext.Current.CancellationToken);

        // Assert
        result.Should().BeEmpty();
    }
}