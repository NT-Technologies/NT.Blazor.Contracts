using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;
using System.Globalization;

namespace NT.Blazor.Contracts.Scenarios.Responses;

public class StreamThenFailAsyncIntegrationTests(ScenarioServer _server) {
    private readonly ResponseScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task ServerThrowsAfterStreaming_SurfacesAnExceptionToTheEnumerator() {
        // Arrange: the server throws once the item has arrived; the timeout fails the test instead of hanging if it never does
        var id = _server.Log.NextId().ToString(CultureInfo.InvariantCulture);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var received = new List<ItemDto>();

        // Act
        var act = async () => {
            await foreach (var item in await _client.StreamThenFailAsync(id, timeout.Token)) {
                received.Add(item);
                _server.Log.Signal(id);
            }
        };

        // Assert
        await act.Should().ThrowAsync<IOException>();
        received.Should().Equal(new ItemDto(1, "item 1"));
    }
}