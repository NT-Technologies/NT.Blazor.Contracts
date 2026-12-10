using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Responses;

public class GetSizeAsyncIntegrationTests(ScenarioServer _server) {
    private readonly ResponseScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task LongPastDoublePrecision_ArrivesExactly() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetSizeAsync(TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be(9_007_199_254_740_993L);
    }
}