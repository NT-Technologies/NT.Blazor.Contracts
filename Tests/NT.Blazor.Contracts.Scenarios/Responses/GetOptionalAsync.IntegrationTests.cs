using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Responses;

public class GetOptionalAsyncIntegrationTests(ScenarioServer _server) {
    private readonly ResponseScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task Found_ReturnsTheItem() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetOptionalAsync(3, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be(new ItemDto(3, "item 3"));
    }

    [Fact]
    public async Task Missing_ReturnsNull() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetOptionalAsync(0, TestContext.Current.CancellationToken);

        // Assert
        result.Should().BeNull();
    }
}