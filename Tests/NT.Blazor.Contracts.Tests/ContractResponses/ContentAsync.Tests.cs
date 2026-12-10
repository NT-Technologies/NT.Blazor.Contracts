using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Net;
using Xunit;
using ContractExc = NT.Blazor.Contracts.ContractException;
using Responses = NT.Blazor.Contracts.ContractResponses;

namespace NT.Blazor.Contracts.Tests.ContractResponses;

public class ContentAsyncTests {

    private static (HttpResponseMessage Response, StubHandler.TrackedContent Body) Respond(HttpStatusCode status) {
        var body = new StubHandler.TrackedContent("", "text/plain");
        return (new HttpResponseMessage(status) { Content = body }, body);
    }

    private static Task<IContractResponse<T>> Wrap<T>(HttpResponseMessage? response, T? content, Exception? error) => Task.FromResult<IContractResponse<T>>(new ContractResponse<T>(response, content, error));

    private static ContractExc Failure(HttpStatusCode status) => new(HttpMethod.Get, new Uri("http://x/a"), status, null, "details");

    [Fact]
    public async Task Success_ReturnsContentAndDisposesTheResponse() {
        // Arrange
        var (response, body) = Respond(HttpStatusCode.OK);

        // Act
        var content = await Responses.ContentAsync(Wrap(response, "value", null));

        // Assert
        content.Should().Be("value");
        body.Disposed.Should().BeTrue();
    }

    [Fact]
    public async Task NoContent_ReturnsDefaultAndDisposesTheResponse() {
        // Arrange
        var (response, body) = Respond(HttpStatusCode.NoContent);

        // Act
        var content = await Responses.ContentAsync(Wrap<string>(response, null, null));

        // Assert
        content.Should().BeNull();
        body.Disposed.Should().BeTrue();
    }

    [Fact]
    public async Task StreamContent_IsNotDisposedBecauseTheCallerStillReadsIt() {
        // Arrange
        var (response, body) = Respond(HttpStatusCode.OK);
        using var stream = new MemoryStream([1, 2, 3]);

        // Act
        var content = await Responses.ContentAsync(Wrap<Stream>(response, stream, null));

        // Assert
        content.Should().BeSameAs(stream);
        body.Disposed.Should().BeFalse();
        stream.CanRead.Should().BeTrue();
    }

    [Fact]
    public async Task AsyncDisposableContent_IsNotDisposedAndKeepsTheResponseAlive() {
        // Arrange
        var (response, body) = Respond(HttpStatusCode.OK);
        var stream = new AsyncOnly();

        // Act
        var content = await Responses.ContentAsync(Wrap<AsyncOnly>(response, stream, null));

        // Assert
        content.Should().BeSameAs(stream);
        stream.Disposed.Should().BeFalse();
        body.Disposed.Should().BeFalse();
    }

    [Fact]
    public async Task Failure_DisposesTheResponseAndThrowsTheContractExc() {
        // Arrange
        var (response, body) = Respond(HttpStatusCode.InternalServerError);
        var error = Failure(HttpStatusCode.InternalServerError);

        // Act
        var act = () => Responses.ContentAsync(Wrap<string>(response, null, error));

        // Assert
        (await act.Should().ThrowAsync<ContractExc>()).Which.Should().BeSameAs(error);
        body.Disposed.Should().BeTrue();
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task AuthorizationFailure_ThrowsUnauthorizedAccessExceptionWrappingTheError(HttpStatusCode status) {
        // Arrange
        var (response, body) = Respond(status);
        var error = Failure(status);

        // Act
        var act = () => Responses.ContentAsync(Wrap<string>(response, null, error));

        // Assert
        var thrown = (await act.Should().ThrowAsync<UnauthorizedAccessException>()).Which;
        thrown.InnerException.Should().BeSameAs(error);
        thrown.Message.Should().Be(error.Message);
        body.Disposed.Should().BeTrue();
    }

    [Fact]
    public async Task TransportFailure_ThrowsTheOriginalException() {
        // Arrange
        var error = new HttpRequestException("down");

        // Act
        var act = () => Responses.ContentAsync(Wrap<string>(null, null, error));

        // Assert
        (await act.Should().ThrowAsync<HttpRequestException>()).Which.Should().BeSameAs(error);
    }

    private sealed class AsyncOnly : IAsyncDisposable {
        public bool Disposed { get; private set; }

        public ValueTask DisposeAsync() {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }
}