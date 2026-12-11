using Microsoft.Extensions.DependencyInjection;
using NT.Blazor.Contracts.Scenarios.Authorization;
using NT.Blazor.Contracts.Scenarios.Contracts;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Access;

public class GetCallerAsyncIntegrationTests(ScenarioServer _server) {

    [Fact]
    public async Task VersionedEndpoint_ClassSeesTheRequestUser() {
        // Arrange
        var client = new AccessScenariosClient(_server.Client("caller", Policies.CanRead));

        // Act
        var name = await client.GetCallerAsync(TestContext.Current.CancellationToken);

        // Assert
        name.Should().Be("caller");
    }

    [Fact]
    public async Task InProcess_ClassSeesTheProvidersUser() {
        // Arrange
        using var services = _server.InProcess("caller", Policies.CanRead);
        using var scope = services.CreateScope();
        var scenarios = scope.ServiceProvider.GetRequiredService<IAccessScenarios>();

        // Act
        var name = await scenarios.GetCallerAsync(TestContext.Current.CancellationToken);

        // Assert
        name.Should().Be("caller");
    }
}