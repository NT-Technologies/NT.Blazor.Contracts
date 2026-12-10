using NT.Blazor.Contracts.Scenarios.Infrastructure;
using System.Net;

namespace NT.Blazor.Contracts.Scenarios.Attributes;

public class GetLimitedAsyncIntegrationTests(ScenarioServer _server) {
    private readonly AttributeScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task FirstCallInTheWindow_Answers() {
        // Arrange: a path no other test calls, so the limit is this test's own
        var key = Guid.NewGuid();

        // Act
        var result = await _client.GetLimitedAsync(key, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be(key);
    }

    [Fact]
    public async Task SecondCallInTheWindow_ThrowsTooManyRequests() {
        // Arrange
        var key = Guid.NewGuid();
        await _client.GetLimitedAsync(key, TestContext.Current.CancellationToken);

        // Act
        var act = () => _client.GetLimitedAsync(key, TestContext.Current.CancellationToken);

        // Assert
        (await act.Should().ThrowAsync<ContractException>()).Which.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }
}