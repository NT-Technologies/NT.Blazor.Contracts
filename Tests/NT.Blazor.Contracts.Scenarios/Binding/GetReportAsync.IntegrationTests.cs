using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;
using NTComponents.Virtualization;
using System.Text;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class GetReportAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task ItemsRequestAndFilter_BindsBothWithTheirBindAsync() {
        // Arrange
        var request = new NTItemsProviderRequest { StartIndex = 0, Count = 20 };
        var filter = new ReportFilter { StartDate = new(2024, 1, 1), EndDate = new(2024, 12, 31), GroupIds = [1, 2], IncludeArchived = true, OwnerId = 9, Tags = ["a", "b"] };

        // Act
        var result = await _client.GetReportAsync(request, filter, TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("0|20|2024-01-01|2024-12-31|[1,2]|True|9|[a,b]");
    }

    [Fact]
    public async Task Export_ReturnsTheFileFromTheOverloadedEndpoint() {
        // Arrange
        var filter = new ReportFilter { StartDate = new(2024, 1, 1), EndDate = new(2024, 1, 31), GroupIds = [3] };

        // Act
        var result = await _client.GetReportAsync(filter, TestContext.Current.CancellationToken);

        // Assert
        result.Value.Filename.Should().Be("report.csv");
        Encoding.UTF8.GetString(result.Value.Contents.ByteArray!).Should().Be("2024-01-01|2024-01-31|[3]");
    }
}