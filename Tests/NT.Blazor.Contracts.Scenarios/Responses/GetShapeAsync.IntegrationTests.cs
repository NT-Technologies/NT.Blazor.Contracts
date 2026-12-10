using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Responses;

public class GetShapeAsyncIntegrationTests(ScenarioServer _server) {
    private readonly ResponseScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task OddId_ReturnsACircle() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetShapeAsync(3, TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(new CircleDto("circle", 3));
    }

    [Fact]
    public async Task EvenId_ReturnsASquare() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetShapeAsync(4, TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(new SquareDto("square", 4));
    }

    [Fact]
    public async Task Zero_SucceedsWithNull() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetShapeAsync(0, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccessful.Should().BeTrue();
        result.Value.Should().BeNull();
    }
}