using NT.Blazor.Contracts.Scenarios.Authorization;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Access;

public class GetWriteAsyncIntegrationTests(ScenarioServer _server) {
    private readonly AccessScenariosClient _client = new(_server.Client("user", Policies.CanRead));

    [Fact]
    public async Task BothPolicies_Answers() {
        // Arrange
        var client = new AccessScenariosClient(_server.Client("user", Policies.CanRead, Policies.CanWrite));

        // Act
        var result = await client.GetWriteAsync(TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("write");
    }

    [Fact]
    public async Task InterfacePolicyOnly_ThrowsUnauthorizedAccess() {
        // Arrange: nothing to set up

        // Act
        var act = () => _client.GetWriteAsync(TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }
}