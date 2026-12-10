using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class PutEnumerableAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task EnumerableBody_BindsEveryItem() {
        // Arrange
        var id = _server.Log.NextId();
        IEnumerable<ItemDto> items = [new(1, "a"), new(2, "b")];

        // Act
        var result = await _client.PutEnumerableAsync(id, items, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccessful.Should().BeTrue();
        _server.Log.Take(id).Should().Be("[a,b]");
    }
}