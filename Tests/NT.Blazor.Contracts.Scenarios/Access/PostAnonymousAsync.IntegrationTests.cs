using NT.Blazor.Contracts.Scenarios.Authorization;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Access;

public class PostAnonymousAsyncIntegrationTests(ScenarioServer _server) {
    private readonly AccessScenariosClient _client = new(_server.Client("user", Policies.CanRead));

    [Fact]
    public async Task Anonymous_BindsQueryAndHeader() {
        // Arrange
        var client = new AccessScenariosClient(_server.Client());
        var id = _server.Log.NextId();

        // Act
        var result = await client.PostAnonymousAsync(id, "tok", "cap", TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(id);
        _server.Log.Take(id).Should().Be("tok|cap");
    }
}