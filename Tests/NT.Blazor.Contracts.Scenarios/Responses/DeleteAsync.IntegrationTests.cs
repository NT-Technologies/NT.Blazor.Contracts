using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Responses;

public class DeleteAsyncIntegrationTests(ScenarioServer _server) {
    private readonly ResponseScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task SignedIn_Deletes() {
        // Arrange
        var id = _server.Log.NextId().ToString(System.Globalization.CultureInfo.InvariantCulture);

        // Act
        var result = await _client.DeleteAsync(id, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccessful.Should().BeTrue();
        _server.Log.Take(id).Should().Be("deleted");
    }

    [Fact]
    public async Task Anonymous_FailsWithUnauthorizedAccess() {
        // Arrange
        var anonymous = new ResponseScenariosClient(_server.Client());
        var id = _server.Log.NextId().ToString(System.Globalization.CultureInfo.InvariantCulture);

        // Act
        var result = await anonymous.DeleteAsync(id, TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().BeOfType<UnauthorizedAccessException>();
        _server.Log.Take(id).Should().BeNull();
    }
}