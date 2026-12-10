using Microsoft.Extensions.DependencyInjection;
using NT.Blazor.Contracts.Scenarios.Authorization;
using NT.Blazor.Contracts.Scenarios.Contracts;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Access;

public class GetReadAsyncIntegrationTests(ScenarioServer _server) {
    private readonly AccessScenariosClient _client = new(_server.Client("user", Policies.CanRead));

    [Fact]
    public async Task WithPolicy_Answers() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetReadAsync(TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("read");
    }

    [Fact]
    public async Task WithoutPolicy_ThrowsUnauthorizedAccess() {
        // Arrange
        var client = new AccessScenariosClient(_server.Client("user"));

        // Act
        var act = () => client.GetReadAsync(TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Anonymous_ThrowsUnauthorizedAccess() {
        // Arrange
        var client = new AccessScenariosClient(_server.Client());

        // Act
        var act = () => client.GetReadAsync(TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task InProcessWithPolicy_Answers() {
        // Arrange
        using var services = _server.InProcess("user", Policies.CanRead);
        var scenarios = services.GetRequiredService<IAccessScenarios>();

        // Act
        var result = await scenarios.GetReadAsync(TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("read");
    }

    [Fact]
    public async Task InProcessWithoutPolicy_ThrowsUnauthorizedAccess() {
        // Arrange
        using var services = _server.InProcess("user");
        var scenarios = services.GetRequiredService<IAccessScenarios>();

        // Act
        var act = () => scenarios.GetReadAsync(TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }
}