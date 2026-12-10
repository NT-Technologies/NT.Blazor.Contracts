using NT.Blazor.Contracts.Scenarios.Infrastructure;
using System.Net;

namespace NT.Blazor.Contracts.Scenarios.Attributes;

public class GetDisabledFeatureAsyncIntegrationTests(ScenarioServer _server) {
    private readonly AttributeScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task DisabledFeature_ThrowsNotFound() {
        // Arrange: nothing to set up

        // Act
        var act = () => _client.GetDisabledFeatureAsync(TestContext.Current.CancellationToken);

        // Assert
        (await act.Should().ThrowAsync<ContractException>()).Which.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}