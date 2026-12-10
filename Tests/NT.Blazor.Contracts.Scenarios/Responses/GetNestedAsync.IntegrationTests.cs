using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Responses;

public class GetNestedAsyncIntegrationTests(ScenarioServer _server) {
    private readonly ResponseScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task NestedResult_RoundTripsCollectionsAndDictionaries() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetNestedAsync("n1", TestContext.Current.CancellationToken);

        // Assert
        result.Should().BeEquivalentTo(new NestedDto("n1", "nested") { Numbers = [1, 2], Groups = new Dictionary<int, IEnumerable<ItemDto>> { [7] = [new(1, "item 1"), new(2, "item 2")] } });
    }
}