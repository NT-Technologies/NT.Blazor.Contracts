using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;
using System.Text;

namespace NT.Blazor.Contracts.Scenarios.Responses;

public class UploadWithProgressAsyncIntegrationTests(ScenarioServer _server) {
    private readonly ResponseScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task Files_StreamAnEventPerFile() {
        // Arrange
        List<Stream> files = [new MemoryStream(Encoding.UTF8.GetBytes("abc")), new MemoryStream(new byte[10])];
        ItemDto[] descriptions = [new(1, "first"), new(2, "second")];

        // Act
        var result = await _client.UploadWithProgressAsync(9, descriptions, files, ["text/plain", "application/octet-stream"], ["a.txt", "b.bin"], TestContext.Current.CancellationToken);
        var progress = await result.Value.ToListAsync(TestContext.Current.CancellationToken);

        // Assert
        progress.Should().Equal(new ProgressDto(0, "first:a.txt", 3), new ProgressDto(1, "second:b.bin", 10));
    }
}