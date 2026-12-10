using NT.Blazor.Contracts.Scenarios.Infrastructure;
using NTComponents;
using NTComponents.Virtualization;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class GetTnTPageAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task ItemsRequest_BindsWithItsBindAsync() {
        // Arrange
        var request = new TnTItemsProviderRequest { StartIndex = 10, Count = 5, SortOnProperties = [new("Name", SortDirection.Ascending), new("Id", SortDirection.Descending)] };

        // Act
        var result = await _client.GetTnTPageAsync(request, "abc", ["x", "y"], TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("10|5|[Name:Ascending,Id:Descending]|abc|[x,y]");
    }
}