using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;
using NTResult.Exceptions;

namespace NT.Blazor.Contracts.Scenarios.Responses;

public class StreamResultAsyncIntegrationTests(ScenarioServer _server) {
    private readonly ResponseScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task Success_StreamsTheItems() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.StreamResultAsync(2, TestContext.Current.CancellationToken);
        var items = await result.Value.ToListAsync(TestContext.Current.CancellationToken);

        // Assert
        items.Should().Equal(new ItemDto(1, "item 1"), new ItemDto(2, "item 2"));
    }

    [Fact]
    public async Task Failure_FailsWithNotFound() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.StreamResultAsync(-1, TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().BeOfType<NotFoundException>();
    }
}