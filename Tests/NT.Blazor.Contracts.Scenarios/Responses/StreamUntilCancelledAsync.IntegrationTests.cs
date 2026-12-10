using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Responses;

public class StreamUntilCancelledAsyncIntegrationTests(ScenarioServer _server) {
    private readonly ResponseScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task CallerCancelsMidStream_StopsTheClientEnumeration() {
        // Arrange
        var id = _server.Log.NextId().ToString(System.Globalization.CultureInfo.InvariantCulture);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var received = new List<ItemDto>();

        // Act
        var act = async () => {
            await foreach (var item in await _client.StreamUntilCancelledAsync(id, cts.Token)) {
                received.Add(item);
                await cts.CancelAsync();
            }
        };

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        received.Should().Equal(new ItemDto(1, "item 1"));
    }

    [Fact]
    public async Task CallerCancelsMidStream_StopsTheServerEnumeration() {
        // Arrange
        var id = _server.Log.NextId().ToString(System.Globalization.CultureInfo.InvariantCulture);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        // Act
        try {
            await foreach (var _ in await _client.StreamUntilCancelledAsync(id, cts.Token)) {
                await cts.CancelAsync();
            }
        }
        catch (OperationCanceledException) {
            // expected: the caller cancelled
        }

        // Assert
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        string? stopped = null;
        while (stopped is null && !timeout.IsCancellationRequested) {
            stopped = _server.Log.Take(id);
            if (stopped is null) {
                await Task.Delay(10, timeout.Token).ContinueWith(_ => { }, CancellationToken.None);
            }
        }

        stopped.Should().Be("stopped");
    }
}