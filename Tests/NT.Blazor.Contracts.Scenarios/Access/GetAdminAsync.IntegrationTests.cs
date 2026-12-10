using Microsoft.Extensions.DependencyInjection;
using NT.Blazor.Contracts.Scenarios.Authorization;
using NT.Blazor.Contracts.Scenarios.Contracts;
using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;
using NTResult.Exceptions;

namespace NT.Blazor.Contracts.Scenarios.Access;

public class GetAdminAsyncIntegrationTests(ScenarioServer _server) {
    private readonly AccessScenariosClient _client = new(_server.Client("user", Policies.CanRead));

    [Fact]
    public async Task AdminPerson_Answers() {
        // Arrange
        var client = new AccessScenariosClient(_server.Client("user", Policies.CanRead, Policies.Admin));

        // Act
        var result = await client.GetAdminAsync(TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(new ItemDto(1, "admin"));
    }

    [Fact]
    public async Task OperatorPerson_Answers() {
        // Arrange
        var client = new AccessScenariosClient(_server.Client("user", Policies.CanRead, Policies.Operator));

        // Act
        var result = await client.GetAdminAsync(TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(new ItemDto(1, "admin"));
    }

    [Fact]
    public async Task WithoutRole_FailsWithForbidden() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetAdminAsync(TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().BeOfType<ForbiddenException>();
    }

    [Fact]
    public async Task ServiceAccount_FailsWithForbidden() {
        // Arrange
        var client = new AccessScenariosClient(_server.Client("robot", Policies.CanRead, Policies.Admin, Policies.ServiceAccount));

        // Act
        var result = await client.GetAdminAsync(TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().BeOfType<ForbiddenException>();
    }

    [Fact]
    public async Task InProcessServiceAccount_FailsWithUnauthorizedAccess() {
        // Arrange
        using var services = _server.InProcess("user", Policies.CanRead, Policies.Admin, Policies.ServiceAccount);
        var scenarios = services.GetRequiredService<IAccessScenarios>();

        // Act
        var result = await scenarios.GetAdminAsync(TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().BeOfType<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task InProcessAdminPerson_Answers() {
        // Arrange
        using var services = _server.InProcess("user", Policies.CanRead, Policies.Admin);
        var scenarios = services.GetRequiredService<IAccessScenarios>();

        // Act
        var result = await scenarios.GetAdminAsync(TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(new ItemDto(1, "admin"));
    }
}