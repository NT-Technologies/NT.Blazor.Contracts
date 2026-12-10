using NT.Blazor.Contracts.Scenarios.Infrastructure;
using System.Text;

namespace NT.Blazor.Contracts.Scenarios.Responses;

public class GetFileAsyncIntegrationTests(ScenarioServer _server) {
    private readonly ResponseScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task File_ReadsNameTypeAndContent() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetFileAsync([2, 1], TestContext.Current.CancellationToken);

        // Assert
        result.Value.Filename.Should().Be("items.txt");
        result.Value.ContentType.Should().StartWith("text/plain");
        Encoding.UTF8.GetString(result.Value.Contents.ByteArray!).Should().Be("[1,2]");
    }
}