using NT.Blazor.Contracts.Scenarios.Infrastructure;
using NTResult.Exceptions;

namespace NT.Blazor.Contracts.Scenarios.Responses;

public class GetStreamAsyncIntegrationTests(ScenarioServer _server) {
    private readonly ResponseScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task Found_ReadsTheBytes() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetStreamAsync(7, TestContext.Current.CancellationToken);

        // Assert
        result.Value.Filename.Should().Be("7.bin");
        result.Value.Contents.ByteArray.Should().Equal(1, 2, 7);
    }

    [Fact]
    public async Task NotFound_FailsWithNotFound() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetStreamAsync(404, TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().BeOfType<NotFoundException>();
    }
}