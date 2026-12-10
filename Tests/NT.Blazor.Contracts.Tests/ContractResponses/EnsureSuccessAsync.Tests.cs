using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Net;
using Xunit;
using ContractExc = NT.Blazor.Contracts.ContractException;
using Responses = NT.Blazor.Contracts.ContractResponses;

namespace NT.Blazor.Contracts.Tests.ContractResponses;

public class EnsureSuccessAsyncTests {

    private static (Task<IContractResponse> Result, StubHandler.TrackedContent Body) Respond(HttpStatusCode status, Exception? error) {
        var body = new StubHandler.TrackedContent("", "text/plain");
        return (Task.FromResult<IContractResponse>(new ContractResponse(new HttpResponseMessage(status) { Content = body }, error)), body);
    }

    [Fact]
    public async Task Success_CompletesAndDisposesTheResponse() {
        // Arrange
        var (result, body) = Respond(HttpStatusCode.OK, null);

        // Act
        await Responses.EnsureSuccessAsync(result);

        // Assert
        body.Disposed.Should().BeTrue();
    }

    [Fact]
    public async Task Failure_ThrowsTheContractExcAndDisposesTheResponse() {
        // Arrange
        var error = new ContractExc(HttpMethod.Post, new Uri("http://x/a"), HttpStatusCode.Conflict, null, "dup");
        var (result, body) = Respond(HttpStatusCode.Conflict, error);

        // Act
        var act = () => Responses.EnsureSuccessAsync(result);

        // Assert
        (await act.Should().ThrowAsync<ContractExc>()).Which.Should().BeSameAs(error);
        body.Disposed.Should().BeTrue();
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task AuthorizationFailure_ThrowsUnauthorizedAccessException(HttpStatusCode status) {
        // Arrange
        var error = new ContractExc(HttpMethod.Post, new Uri("http://x/a"), status, null, null);
        var (result, body) = Respond(status, error);

        // Act
        var act = () => Responses.EnsureSuccessAsync(result);

        // Assert
        (await act.Should().ThrowAsync<UnauthorizedAccessException>()).Which.InnerException.Should().BeSameAs(error);
        body.Disposed.Should().BeTrue();
    }
}