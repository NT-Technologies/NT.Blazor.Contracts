using Microsoft.AspNetCore.Http;
using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;
using System.Net.Http.Headers;
using System.Text;

namespace NT.Blazor.Contracts.Scenarios.Binding;

public class UploadManyAsyncIntegrationTests(ScenarioServer _server) {
    private readonly BindingScenariosClient _client = new(_server.Client("user"));

    private static MemoryStream Text(string content) => new(Encoding.UTF8.GetBytes(content));

    [Fact]
    public async Task FilesJsonFieldsAndQuery_BindsEach() {
        // Arrange
        Stream[] files = [Text("1"), Text("22")];
        ItemDto[] descriptions = [new(1, "first"), new(2, "second")];

        // Act
        var result = await _client.UploadManyAsync(3, files, ["text/plain", "text/csv"], ["one.txt", "two.csv"], descriptions, new NestedDto("x", "extra"), Text("c"), "image/png", "cover.png", "a note", TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("3|[one.txt:text/plain:1,two.csv:text/csv:22]|[first,second]|extra|cover.png|image/png|c|a note");
    }

    [Fact]
    public async Task OptionalPartsLeftOut_BindsNulls() {
        // Arrange: nothing to set up

        // Act
        var result = await _client.UploadManyAsync(3, [Text("1")], ["text/plain"], ["one.txt"], [], cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be("3|[one.txt:text/plain:1]|[]|null|null|null|null|null");
    }

    [Fact]
    public async Task FewerContentTypesThanFiles_ThrowsBeforeSending() {
        // Arrange
        Stream[] files = [Text("1"), Text("2")];

        // Act
        var act = () => _client.UploadManyAsync(3, files, ["text/plain"], ["one.txt", "two.txt"], [], cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*2 streams and 1 content types*");
    }

    [Fact]
    public async Task MalformedJsonField_IsABadRequest() {
        // Arrange
        using var http = _server.Client("user");
        using var form = new MultipartFormDataContent { { new StreamContent(Text("1")) { Headers = { ContentType = new MediaTypeHeaderValue("text/plain") } }, "files", "one.txt" }, { new StringContent("{not json"), "descriptions" } };

        // Act
        var act = () => http.PutAsync("/api/v1.0/binding/uploads/3", form, TestContext.Current.CancellationToken);

        // Assert
        // Kestrel answers 400; TestServer rethrows the exception instead
        (await act.Should().ThrowAsync<BadHttpRequestException>().WithMessage("*descriptions*valid JSON*")).Which.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task NullJsonField_IsABadRequest() {
        // Arrange
        using var http = _server.Client("user");
        using var form = new MultipartFormDataContent { { new StreamContent(Text("1")) { Headers = { ContentType = new MediaTypeHeaderValue("text/plain") } }, "files", "one.txt" }, { new StringContent("null"), "descriptions" } };

        // Act
        var act = () => http.PutAsync("/api/v1.0/binding/uploads/3", form, TestContext.Current.CancellationToken);

        // Assert
        // Kestrel answers 400; TestServer rethrows the exception instead
        (await act.Should().ThrowAsync<BadHttpRequestException>().WithMessage("*Form field 'descriptions' is required.*")).Which.StatusCode.Should().Be(400);
    }
}