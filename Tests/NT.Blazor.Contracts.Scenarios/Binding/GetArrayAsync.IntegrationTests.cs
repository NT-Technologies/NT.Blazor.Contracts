using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class GetArrayAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task Values_BindsARepeatedKey() {
        // Arrange
        string[] values = ["a", "b c", "d,e"];

        // Act
        var result = await _client.GetArrayAsync(values, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("[a,b c,d,e]");
    }

    [Fact]
    public async Task Null_BindsAnEmptyArray() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetArrayAsync(null, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("[]");
    }
}