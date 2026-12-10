using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Responses;

public class StreamAsyncIntegrationTests(ScenarioServer _server) {
    private readonly ResponseScenariosClient _client = new(_server.Client("user"));

    [Fact]
    public async Task Count_StreamsEachItemInOrder() {
        // Arrange: nothing to set up

        // Act
        var items = await (await _client.StreamAsync(3, TestContext.Current.CancellationToken)).ToListAsync(TestContext.Current.CancellationToken);

        // Assert
        items.Should().Equal(new ItemDto(1, "item 1"), new ItemDto(2, "item 2"), new ItemDto(3, "item 3"));
    }

    [Fact]
    public async Task Zero_StreamsNothing() {
        // Arrange: nothing to set up

        // Act
        var items = await (await _client.StreamAsync(0, TestContext.Current.CancellationToken)).ToListAsync(TestContext.Current.CancellationToken);

        // Assert
        items.Should().BeEmpty();
    }

    [Fact]
    public async Task Endpoint_AnswersWithServerSentEvents() {
        // Arrange
        using var http = _server.Client("user");

        // Act
        using var response = await http.GetAsync("/api/v1.0/responses/events/2", TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Assert
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/event-stream");
        body.Should().Contain("data: {\"id\":1,\"name\":\"item 1\"}");
    }
}