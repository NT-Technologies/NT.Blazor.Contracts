using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class PostNestedAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task NestedBody_RoundTripsCollectionsAndDictionaries() {
        // Arrange
        var dto = new NestedDto("n1", "Name") { Numbers = [1, 2], Groups = new Dictionary<int, IEnumerable<ItemDto>> { [2] = [new(1, "a"), new(2, "b")], [1] = [new(3, "c")] } };

        // Act
        var result = await _client.PostNestedAsync(dto, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("n1|Name|[1,2]|[1=c,2=a+b]");
    }
}