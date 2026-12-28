using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Net;
using Xunit;
using ContractExc = NT.Blazor.Contracts.ContractException;

namespace NT.Blazor.Contracts.Tests.ContractExceptions;

public class CreateAsyncTests {

    private static HttpResponseMessage Response(HttpStatusCode status, HttpContent content, HttpRequestMessage? request = null) => new(status) { Content = content, RequestMessage = request };

    [Fact]
    public async Task WithBody_CarriesBodyStatusRequestMethodAndUri() {
        // Arrange
        using var request = new HttpRequestMessage(HttpMethod.Put, "http://x/items/3");
        using var response = Response(HttpStatusCode.UnprocessableEntity, new StringContent("""{"title":"bad"}"""), request);

        // Act
        var exception = await ContractExc.CreateAsync(response, TestContext.Current.CancellationToken);

        // Assert
        exception.Content.Should().Be("""{"title":"bad"}""");
        exception.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        exception.Method.Should().Be(HttpMethod.Put);
        exception.Uri.Should().Be(new Uri("http://x/items/3"));
        exception.Message.Should().Be("PUT http://x/items/3 returned 422 (Unprocessable Entity).");
    }

    [Fact]
    public async Task EmptyBody_HasNullContent() {
        // Arrange
        using var response = Response(HttpStatusCode.NotFound, new StringContent(""));

        // Act
        var exception = await ContractExc.CreateAsync(response, TestContext.Current.CancellationToken);

        // Assert
        exception.Content.Should().BeNull();
        exception.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task WithoutRequestMessage_DefaultsToGetAndNullUri() {
        // Arrange
        using var response = Response(HttpStatusCode.BadRequest, new StringContent("x"));

        // Act
        var exception = await ContractExc.CreateAsync(response, TestContext.Current.CancellationToken);

        // Assert
        exception.Method.Should().Be(HttpMethod.Get);
        exception.Uri.Should().BeNull();
    }

    [Theory]
    [InlineData("utf8")]
    [InlineData("windows-1252")]
    public async Task UnknownCharset_ReadsTheBodyAsUtf8(string charset) {
        // Arrange
        var content = new ByteArrayContent("caf\u00e9"u8.ToArray());
        content.Headers.TryAddWithoutValidation("Content-Type", $"text/plain; charset={charset}");
        using var response = Response(HttpStatusCode.BadGateway, content);

        // Act
        var exception = await ContractExc.CreateAsync(response, TestContext.Current.CancellationToken);

        // Assert
        exception.StatusCode.Should().Be(HttpStatusCode.BadGateway);
        exception.Content.Should().Be("caf\u00e9");
    }

    [Fact]
    public async Task BodyReadThrowsHttpRequestException_StillCreatedWithNullContent() {
        // Arrange
        using var response = Response(HttpStatusCode.BadGateway, new StubHandler.FailingContent(new HttpRequestException("connection reset")));

        // Act
        var exception = await ContractExc.CreateAsync(response, TestContext.Current.CancellationToken);

        // Assert
        exception.Content.Should().BeNull();
        exception.StatusCode.Should().Be(HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task BodyReadThrowsIOException_StillCreatedWithNullContent() {
        // Arrange
        using var response = Response(HttpStatusCode.InternalServerError, new StubHandler.FailingContent(new IOException("broken pipe")));

        // Act
        var exception = await ContractExc.CreateAsync(response, TestContext.Current.CancellationToken);

        // Assert
        exception.Content.Should().BeNull();
        exception.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
    }

    [Fact]
    public async Task CancelledWhileReadingBody_Throws() {
        // Arrange
        using var response = Response(HttpStatusCode.InternalServerError, new StubHandler.TrackedContent(new StubHandler.GatedStream("partial"u8.ToArray(), new TaskCompletionSource().Task), "text/plain"));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();

        // Act
        var act = () => ContractExc.CreateAsync(response, cancellation.Token);

        // Assert
        await FluentActions.Awaiting(act).Should().ThrowAsync<OperationCanceledException>();
    }
}