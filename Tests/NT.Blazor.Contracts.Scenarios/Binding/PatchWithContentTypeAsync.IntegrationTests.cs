using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;
using SystemTextJsonPatch;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class PatchWithContentTypeAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task JsonPatchContentType_IsAccepted() {
        // Arrange
        var patch = new JsonPatchDocument<PatchDto>();
        patch.Replace(p => p.Enabled, true);
        patch.Replace(p => p.Text, "t");
        patch.Replace(p => p.Tags, ["x", "y"]);

        // Act
        var result = await _client.PatchWithContentTypeAsync(8, patch, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("8|True|t|[x,y]");
    }
}