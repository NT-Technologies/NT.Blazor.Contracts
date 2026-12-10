using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;
using NTComponents.Virtualization;

namespace NT.Blazor.Contracts.Scenarios.Responses;

public class GetSummaryLinesAsyncIntegrationTests(ScenarioServer _server) {
    private readonly ResponseScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task ItemsRequest_ReturnsThatPageOfNestedTypeLines() {
        // Arrange
        var request = new NTItemsProviderRequest { StartIndex = 4, Count = 2 };

        // Act
        var result = await _client.GetSummaryLinesAsync(request, TestContext.Current.CancellationToken);

        // Assert
        result.Value.Items.Should().Equal(new SummaryDto.LineDto(4, 5m), new SummaryDto.LineDto(5, 6.25m));
        result.Value.TotalItemCount.Should().Be(50);
    }
}