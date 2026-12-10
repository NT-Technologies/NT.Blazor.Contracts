using NT.Blazor.Contracts.Scenarios.Infrastructure;
using System.Net;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class GetByGuidAsyncIntegrationTests(ScenarioServer _server) {
    private static readonly Guid _id = Guid.Parse("6f1c2a4e-0b7d-4e59-9a3c-1d2e3f405162");
    private static readonly Guid _owner = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task EveryValue_BindsWithoutLosingPrecision() {
        // Arrange: the largest uint, a long past double precision and a decimal with more places than a double keeps exactly
        const decimal price = 79228162514264.337593543950m;

        // Act
        var result = await _client.GetByGuidAsync(_id, _owner, uint.MaxValue, 9_007_199_254_740_993L, price, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be($"{_id}|{_owner}|4294967295|9007199254740993|79228162514264.337593543950");
    }

    [Fact]
    public async Task OptionalValuesLeftOut_BindsDefaults() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetByGuidAsync(_id, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be($"{_id}|null|0|null|null");
    }

    [Fact]
    public async Task RouteValueNotAGuid_IsNotFound() {
        // Arrange
        using var http = _server.Client("user");

        // Act
        using var response = await http.GetAsync("/api/v1.0/binding/routes/guids/not-a-guid", TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}