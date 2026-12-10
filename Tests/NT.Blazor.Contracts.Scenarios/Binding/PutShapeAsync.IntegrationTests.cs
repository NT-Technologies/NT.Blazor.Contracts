using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class PutShapeAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task BodyHeaderAndQuery_BindsEach() {
        // Arrange
        var shape = new SquareDto("s", 3);

        // Act
        var result = await _client.PutShapeAsync(4, shape, "tok en", true, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("4|square s 3|tok en|True");
    }

    [Fact]
    public async Task NoHeader_BindsNull() {
        // Arrange
        var shape = new SquareDto("s", 3);

        // Act
        var result = await _client.PutShapeAsync(4, shape, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("4|square s 3|null|False");
    }
}