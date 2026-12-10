using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;
using System.Net;
using System.Text;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class UploadAsyncIntegrationTests(ScenarioServer _server, NoAntiforgeryServer _noAntiforgery) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    private static MemoryStream Text(string content) => new(Encoding.UTF8.GetBytes(content));

    [Fact]
    public async Task File_SendsItsNameTypeAndContent() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.UploadAsync(6, Text("hello"), "text/plain", "a.txt", TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(new ItemDto(6, "a.txt|text/plain|hello"));
    }

    [Fact]
    public async Task WithoutAntiforgeryToken_IsRejected() {
        // Arrange
        var client = new BindingScenariosClient(_server.ClientWithoutToken("user"));

        // Act
        var result = await client.UploadAsync(6, Text("hello"), "text/plain", "a.txt", TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().BeOfType<ContractException>().Which.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AppWithoutAntiforgeryServices_UploadsWithoutAToken() {
        // Arrange: on .NET 10 the endpoint's antiforgery metadata fails with a 500 when no middleware is registered, unless MapNTContracts disables the check
        var client = new BindingScenariosClient(_noAntiforgery.ClientWithoutToken("user"));

        // Act
        var result = await client.UploadAsync(6, Text("hello"), "text/plain", "a.txt", TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(new ItemDto(6, "a.txt|text/plain|hello"));
    }
}