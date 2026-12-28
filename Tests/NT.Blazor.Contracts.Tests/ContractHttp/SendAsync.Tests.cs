using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;
using ContractExc = NT.Blazor.Contracts.ContractException;
using Http = NT.Blazor.Contracts.ContractHttp;

namespace NT.Blazor.Contracts.Tests.ContractHttp;

public class SendAsyncTests {
    private static readonly JsonSerializerOptions _json = Http.WithDefaultResolver(new JsonSerializerOptions(JsonSerializerDefaults.Web));

    private static CancellationToken TokenWithin(out CancellationTokenSource source) {
        // A regression that blocks must fail the test, not hang it
        source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        source.CancelAfter(TimeSpan.FromSeconds(10));
        return source.Token;
    }

    private static HttpRequestMessage Get(string uri = "http://x/items/1") => new(HttpMethod.Get, uri);

    [Fact]
    public async Task Stream_ReturnsBeforeBodyCompletes() {
        // Arrange
        var release = new TaskCompletionSource();
        var body = new StubHandler.TrackedContent(new StubHandler.GatedStream("hello"u8.ToArray(), release.Task), "application/octet-stream");
        using var client = StubHandler.Returning(HttpStatusCode.OK, body).CreateClient();
        var token = TokenWithin(out var source);
        using var _ = source;

        try {
            // Act
            using var result = await Http.SendAsync<Stream>(client, Get(), _json, token);
            var buffer = new byte[5];
            var read = await result.Content!.ReadAsync(buffer, token);

            // Assert
            result.IsSuccessful.Should().BeTrue();
            Encoding.UTF8.GetString(buffer, 0, read).Should().Be("hello");
        }
        finally {
            release.TrySetResult();
        }
    }

    [Fact]
    public async Task Stream_ErrorStatus_ReturnsFailureWithoutContent() {
        // Arrange
        using var client = StubHandler.Returning(HttpStatusCode.InternalServerError, new StringContent("boom")).CreateClient();

        // Act
        using var result = await Http.SendAsync<Stream>(client, Get(), _json, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccessful.Should().BeFalse();
        result.Content.Should().BeNull();
        result.Error.Should().BeOfType<ContractExc>().Which.Content.Should().Be("boom");
    }

    [Fact]
    public async Task Json_ReadsWholeBodyAndDeserializes() {
        // Arrange
        var body = new StubHandler.TrackedContent("""{"id":7,"name":"widget"}""", "application/json");
        using var client = StubHandler.Returning(HttpStatusCode.OK, body).CreateClient();

        // Act
        using var result = await Http.SendAsync<Order>(client, Get(), _json, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccessful.Should().BeTrue();
        result.Content.Should().Be(new Order(7, "widget"));
    }

    [Fact]
    public async Task String_ReturnsBodyText() {
        // Arrange
        using var client = StubHandler.Returning(HttpStatusCode.OK, new StringContent("plain text")).CreateClient();

        // Act
        using var result = await Http.SendAsync<string>(client, Get(), _json, TestContext.Current.CancellationToken);

        // Assert
        result.Content.Should().Be("plain text");
    }

    [Fact]
    public async Task NoContentStatus_ReturnsSuccessWithDefaultContent() {
        // Arrange
        using var client = StubHandler.Returning(HttpStatusCode.NoContent).CreateClient();

        // Act
        using var result = await Http.SendAsync<Order>(client, Get(), _json, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccessful.Should().BeTrue();
        result.StatusCode.Should().Be(HttpStatusCode.NoContent);
        result.Content.Should().BeNull();
    }

    [Fact]
    public async Task MalformedJson_ReturnsJsonExceptionKeepingTheResponse() {
        // Arrange
        using var client = StubHandler.Returning(HttpStatusCode.OK, new StringContent("{not json", Encoding.UTF8, "application/json")).CreateClient();

        // Act
        using var result = await Http.SendAsync<Order>(client, Get(), _json, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccessful.Should().BeFalse();
        result.Error.Should().BeAssignableTo<JsonException>();
        result.Response.Should().NotBeNull();
        result.Content.Should().BeNull();
    }

    [Fact]
    public async Task JsonInAnUnknownCharset_ReturnsTheErrorKeepingTheResponse() {
        // Arrange
        using var client = StubHandler.Returning(HttpStatusCode.OK, InUnknownCharset("application/json", """{"id":7,"name":"widget"}""")).CreateClient();

        // Act
        using var result = await Http.SendAsync<Order>(client, Get(), _json, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccessful.Should().BeFalse();
        result.Error.Should().BeOfType<InvalidOperationException>();
        result.Response.Should().NotBeNull();
        result.Content.Should().BeNull();
    }

    [Fact]
    public async Task StringInAnUnknownCharset_ReturnsTheErrorKeepingTheResponse() {
        // Arrange
        using var client = StubHandler.Returning(HttpStatusCode.OK, InUnknownCharset("text/plain", "plain text")).CreateClient();

        // Act
        using var result = await Http.SendAsync<string>(client, Get(), _json, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccessful.Should().BeFalse();
        result.Error.Should().BeOfType<InvalidOperationException>();
        result.Response.Should().NotBeNull();
        result.Content.Should().BeNull();
    }

    [Fact]
    public async Task UnsuccessfulStatusInAnUnknownCharset_ReturnsContractExcWithTheBody() {
        // Arrange
        using var client = StubHandler.Returning(HttpStatusCode.BadGateway, InUnknownCharset("text/html", "proxy error")).CreateClient();

        // Act
        using var result = await Http.SendAsync<Order>(client, Get(), _json, TestContext.Current.CancellationToken);

        // Assert
        var error = result.Error.Should().BeOfType<ContractExc>().Subject;
        error.StatusCode.Should().Be(HttpStatusCode.BadGateway);
        error.Content.Should().Be("proxy error");
    }

    [Fact]
    public async Task UnsuccessfulStatus_ReturnsContractExcDescribingTheRequestAndResponse() {
        // Arrange
        using var client = StubHandler.Returning(HttpStatusCode.NotFound, new StringContent("no such item")).CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Delete, "http://x/items/9");

        // Act
        using var result = await Http.SendAsync<Order>(client, request, _json, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccessful.Should().BeFalse();
        result.StatusCode.Should().Be(HttpStatusCode.NotFound);
        result.Content.Should().BeNull();
        var error = result.Error.Should().BeOfType<ContractExc>().Subject;
        error.StatusCode.Should().Be(HttpStatusCode.NotFound);
        error.Content.Should().Be("no such item");
        error.Method.Should().Be(HttpMethod.Delete);
        error.Uri.Should().Be(new Uri("http://x/items/9"));
    }

    [Fact]
    public async Task HandlerThrowsHttpRequestException_ReturnsErrorWithNullResponse() {
        // Arrange
        var failure = new HttpRequestException("connection refused");
        using var client = StubHandler.Throwing(failure).CreateClient();

        // Act
        using var result = await Http.SendAsync<Order>(client, Get(), _json, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccessful.Should().BeFalse();
        result.Error.Should().BeSameAs(failure);
        result.Response.Should().BeNull();
        result.StatusCode.Should().BeNull();
    }

    [Fact]
    public async Task ClientTimeoutWithoutCallerCancellation_ReturnsErrorWithNullResponse() {
        // Arrange
        using var client = StubHandler.Hanging().CreateClient();
        client.Timeout = TimeSpan.FromMilliseconds(50);
        var token = TokenWithin(out var source);
        using var _ = source;

        // Act
        using var result = await Http.SendAsync<Order>(client, Get(), _json, token);

        // Assert
        result.IsSuccessful.Should().BeFalse();
        result.Error.Should().BeAssignableTo<TaskCanceledException>();
        result.Response.Should().BeNull();
    }

    [Fact]
    public async Task CallerCancellation_Throws() {
        // Arrange
        var started = new TaskCompletionSource();
        using var client = StubHandler.Hanging(started).CreateClient();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var pending = Http.SendAsync<Order>(client, Get(), _json, cancellation.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        // Act
        await cancellation.CancelAsync();

        // Assert
        await FluentActions.Awaiting(() => pending).Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task WithoutBody_Success_ReturnsResponseAndSendsTheRequest() {
        // Arrange
        var handler = StubHandler.Returning(HttpStatusCode.Accepted);
        using var client = handler.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "http://x/jobs");

        // Act
        using var result = await Http.SendAsync(client, request, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccessful.Should().BeTrue();
        result.StatusCode.Should().Be(HttpStatusCode.Accepted);
        handler.Requests.Should().ContainSingle().Which.Should().BeSameAs(request);
    }

    [Fact]
    public async Task WithoutBody_UnsuccessfulStatus_ReturnsContractExcWithoutThrowing() {
        // Arrange
        using var client = StubHandler.Returning(HttpStatusCode.Conflict, new StringContent("dup")).CreateClient();

        // Act
        using var result = await Http.SendAsync(client, Get(), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccessful.Should().BeFalse();
        result.Error.Should().BeOfType<ContractExc>().Which.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task WithoutBody_HandlerThrowsHttpRequestException_ReturnsErrorWithNullResponse() {
        // Arrange
        using var client = StubHandler.Throwing(new HttpRequestException("down")).CreateClient();

        // Act
        using var result = await Http.SendAsync(client, Get(), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().BeOfType<HttpRequestException>();
        result.Response.Should().BeNull();
    }

    /// <summary>A body labelled "utf8", a common misspelling .NET doesn't know.</summary>
    private static ByteArrayContent InUnknownCharset(string mediaType, string text) {
        var content = new ByteArrayContent(Encoding.UTF8.GetBytes(text));
        content.Headers.TryAddWithoutValidation("Content-Type", $"{mediaType}; charset=utf8");
        return content;
    }

    private sealed record Order(int Id, string Name);
}