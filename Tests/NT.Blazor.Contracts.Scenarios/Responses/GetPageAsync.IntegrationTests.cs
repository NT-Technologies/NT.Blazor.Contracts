using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;
using NTComponents.Virtualization;

namespace NT.Blazor.Contracts.Scenarios.Responses;

public class GetPageAsyncIntegrationTests(ScenarioServer _server) {
    private readonly ResponseScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task ItemsRequest_ReturnsThatPage() {
        // Arrange
        var request = new TnTItemsProviderRequest { StartIndex = 5, Count = 3 };

        // Act
        var result = await _client.GetPageAsync(request, TestContext.Current.CancellationToken);

        // Assert
        result.Value.Items.Should().Equal(new ItemDto(5, "item 5"), new ItemDto(6, "item 6"), new ItemDto(7, "item 7"));
        result.Value.TotalItemCount.Should().Be(100);
    }
}