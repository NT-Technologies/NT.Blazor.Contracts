using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Net;
using System.Text.Json;
using Xunit;
using ContractExc = NT.Blazor.Contracts.ContractException;
using Http = NT.Blazor.Contracts.ContractHttp;

namespace NT.Blazor.Contracts.Tests.ContractHttp;

public class StreamAsyncTests {
    private static readonly JsonSerializerOptions _json = Http.WithDefaultResolver(new JsonSerializerOptions(JsonSerializerDefaults.Web));

    private static async Task<List<T>> Collect<T>(IAsyncEnumerable<T> items) {
        var list = new List<T>();
        await foreach (var item in items.WithCancellation(TestContext.Current.CancellationToken)) {
            list.Add(item);
        }

        return list;
    }

    private static (HttpClient Client, StubHandler Handler, StubHandler.TrackedContent Body) Serve(string body, string mediaType) {
        var content = new StubHandler.TrackedContent(body, mediaType);
        var handler = StubHandler.Returning(HttpStatusCode.OK, content);
        return (handler.CreateClient(), handler, content);
    }

    private static HttpRequestMessage Get() => new(HttpMethod.Get, "http://x/feed");

    [Fact]
    public async Task EventStream_ParsesEachEventAsOneJsonItem() {
        // Arrange
        var (client, _, _) = Serve("data: {\"id\":1}\n\ndata: {\"id\":2}\n\n", "text/event-stream");
        using var _ = client;

        // Act
        using var result = await Http.StreamAsync<Item>(client, Get(), _json, TestContext.Current.CancellationToken);
        var items = await Collect(result.Content!);

        // Assert
        items.Should().Equal(new Item(1), new Item(2));
    }

    [Fact]
    public async Task EventStream_OfStrings_YieldsEventDataAsText() {
        // Arrange
        var (client, _, _) = Serve("data: hello world\n\ndata: second\n\n", "text/event-stream");
        using var _ = client;

        // Act
        using var result = await Http.StreamAsync<string>(client, Get(), _json, TestContext.Current.CancellationToken);
        var items = await Collect(result.Content!);

        // Assert
        items.Should().Equal("hello world", "second");
    }

    [Fact]
    public async Task JsonArray_StreamsEachElement() {
        // Arrange
        var (client, _, _) = Serve("""[{"id":1},{"id":2},{"id":3}]""", "application/json");
        using var _ = client;

        // Act
        using var result = await Http.StreamAsync<Item>(client, Get(), _json, TestContext.Current.CancellationToken);
        var items = await Collect(result.Content!);

        // Assert
        items.Should().Equal(new Item(1), new Item(2), new Item(3));
    }

    [Fact]
    public async Task Request_AcceptsEventStreamAndJson() {
        // Arrange
        var (client, handler, _) = Serve("[]", "application/json");
        using var _ = client;

        // Act
        using var result = await Http.StreamAsync<Item>(client, Get(), _json, TestContext.Current.CancellationToken);

        // Assert
        handler.Requests.Single().Headers.Accept.Select(a => a.MediaType).Should().Equal("text/event-stream", "application/json");
    }

    [Fact]
    public async Task EnumeratingToTheEnd_DisposesTheResponse() {
        // Arrange
        var (client, _, body) = Serve("[{\"id\":1}]", "application/json");
        using var _ = client;
        using var result = await Http.StreamAsync<Item>(client, Get(), _json, TestContext.Current.CancellationToken);
        body.Disposed.Should().BeFalse();

        // Act
        await Collect(result.Content!);

        // Assert
        body.Disposed.Should().BeTrue();
    }

    [Fact]
    public async Task BreakingOutEarly_DisposesTheResponse() {
        // Arrange
        var (client, _, body) = Serve("data: {\"id\":1}\n\ndata: {\"id\":2}\n\n", "text/event-stream");
        using var _ = client;
        using var result = await Http.StreamAsync<Item>(client, Get(), _json, TestContext.Current.CancellationToken);
        Item? first = null;

        // Act
        await foreach (var item in result.Content!.WithCancellation(TestContext.Current.CancellationToken)) {
            first = item;
            break;
        }

        // Assert
        first.Should().Be(new Item(1));
        body.Disposed.Should().BeTrue();
    }

    [Fact]
    public async Task DisposingTheContractResponseFirst_ReleasesTheResponse() {
        // Arrange
        var (client, _, body) = Serve("[{\"id\":1}]", "application/json");
        using var _ = client;
        var result = await Http.StreamAsync<Item>(client, Get(), _json, TestContext.Current.CancellationToken);

        // Act
        result.Dispose();

        // Assert
        body.Disposed.Should().BeTrue();
    }

    [Fact]
    public async Task ErrorStatus_ReturnsFailureWithoutStreamOrThrow() {
        // Arrange
        using var client = StubHandler.Returning(HttpStatusCode.Forbidden, new StringContent("denied")).CreateClient();

        // Act
        using var result = await Http.StreamAsync<Item>(client, Get(), _json, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccessful.Should().BeFalse();
        result.Content.Should().BeNull();
        result.Error.Should().BeOfType<ContractExc>().Which.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task HandlerThrowsHttpRequestException_ReturnsErrorWithNullResponse() {
        // Arrange
        using var client = StubHandler.Throwing(new HttpRequestException("down")).CreateClient();

        // Act
        using var result = await Http.StreamAsync<Item>(client, Get(), _json, TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().BeOfType<HttpRequestException>();
        result.Response.Should().BeNull();
        result.Content.Should().BeNull();
    }

    private sealed record Item(int Id);
}