using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class DeleteChildAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task SeveralRouteValues_BindsEachAndSucceeds() {
        // Arrange
        var id = _server.Log.NextId();

        // Act
        var result = await _client.DeleteChildAsync(id, 7, Category.Third, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccessful.Should().BeTrue();
        _server.Log.Take(id).Should().Be("7|Third");
    }
}