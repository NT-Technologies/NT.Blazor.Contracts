using NT.Blazor.Contracts.Scenarios.Infrastructure;
using NTComponents.Virtualization;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class GetNTPageAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task ItemsRequest_RoundTripsItsSorts() {
        // Arrange
        var request = new NTItemsProviderRequest { StartIndex = 3, Count = 4, Sorts = ["Name", "-Id"] };
        var expected = Echo.Of(3, 4, request.SortOnProperties.Select(s => $"{s.Key}:{s.Value}"), "abc");

        // Act
        var result = await _client.GetNTPageAsync(request, "abc", TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be(expected);
    }
}