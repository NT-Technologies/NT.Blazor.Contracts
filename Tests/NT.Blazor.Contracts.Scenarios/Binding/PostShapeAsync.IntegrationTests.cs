using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class PostShapeAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task DerivedBody_KeepsItsType() {
        // Arrange
        var shape = new CircleDto("c", 1.5);

        // Act
        var result = await _client.PostShapeAsync(shape, TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(new ItemDto(1, "circle c 1.5"));
    }
}