using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class GetScalarsAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task EveryValue_BindsEachFromTheQueryString() {
        // Arrange
        var time = new DateTimeOffset(2024, 2, 29, 13, 45, 0, TimeSpan.FromHours(2));

        // Act
        var result = await _client.GetScalarsAsync("a&b", Category.Second, true, new DateOnly(2024, 2, 29), time, StatusFlags.A | StatusFlags.C, true, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("a&b|Second|True|2024-02-29|2024-02-29T13:45:00.0000000+02:00|A, C|True");
    }

    [Fact]
    public async Task NoValues_BindsNullsAndDefaults() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.GetScalarsAsync(cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("null|null|null|null|null|null|False");
    }
}