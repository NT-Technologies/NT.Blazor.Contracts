using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;
using SystemTextJsonPatch;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class PatchWithTokenAsyncIntegrationTests(ScenarioServer _server) {
    private static readonly Guid _id = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task PatchAndToken_BindsTheBodyAndTheQueryValue() {
        // Arrange
        var token = Guid.Parse("99999999-8888-7777-6666-555555555555");
        var patch = new JsonPatchDocument<PatchDto>();
        patch.Replace(p => p.Text, "t");

        // Act
        var result = await _client.PatchWithTokenAsync(_id, patch, token, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be($"{_id}|False|t|null|{token}");
    }

    [Fact]
    public async Task TokenLeftOut_BindsNull() {
        // Arrange
        var patch = new JsonPatchDocument<PatchDto>();
        patch.Replace(p => p.Enabled, true);

        // Act
        var result = await _client.PatchWithTokenAsync(_id, patch, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be($"{_id}|True|null|null|null");
    }
}