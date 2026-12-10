using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Responses;

public class GetCollectionAsyncIntegrationTests(ScenarioServer _server) {
    private readonly ResponseScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task Count_ReturnsThatManyItems() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetCollectionAsync(2, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Equal(new ItemDto(1, "item 1"), new ItemDto(2, "item 2"));
    }
}