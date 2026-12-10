using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Responses;

public class StreamTextAsyncIntegrationTests(ScenarioServer _server) {
    private readonly ResponseScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task Text_StreamsEachEventAsIs() {
        // Arrange: nothing to set up

        // Act
        var lines = await (await _client.StreamTextAsync(TestContext.Current.CancellationToken)).ToListAsync(TestContext.Current.CancellationToken);

        // Assert
        lines.Should().Equal("plain text", "two\nlines");
    }
}