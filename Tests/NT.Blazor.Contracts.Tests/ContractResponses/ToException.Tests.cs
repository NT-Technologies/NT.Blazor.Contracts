using AwesomeAssertions;
using System.Net;
using Xunit;
using ContractExc = NT.Blazor.Contracts.ContractException;
using Responses = NT.Blazor.Contracts.ContractResponses;

namespace NT.Blazor.Contracts.Tests.ContractResponses;

public class ToExceptionTests {

    [Fact]
    public void OtherStatus_ReturnsTheResponsesOwnError() {
        // Arrange
        var error = new ContractExc(HttpMethod.Get, null, HttpStatusCode.NotFound, null, null);
        using var response = new ContractResponse(new HttpResponseMessage(HttpStatusCode.NotFound), error);

        // Act
        var exception = Responses.ToException(response);

        // Assert
        exception.Should().BeSameAs(error);
    }

    [Fact]
    public void Unauthorized_WithoutError_ReturnsUnauthorizedAccessExceptionWithoutInner() {
        // Arrange
        using var response = new ContractResponse(new HttpResponseMessage(HttpStatusCode.Unauthorized), null);

        // Act
        var exception = Responses.ToException(response);

        // Assert
        exception.Should().BeOfType<UnauthorizedAccessException>().Which.InnerException.Should().BeNull();
    }

    [Fact]
    public void SuccessfulResponse_ReturnsInvalidOperationException() {
        // Arrange
        using var response = new ContractResponse(new HttpResponseMessage(HttpStatusCode.OK), null);

        // Act
        var exception = Responses.ToException(response);

        // Assert
        exception.Should().BeOfType<InvalidOperationException>().Which.Message.Should().Be("The call succeeded.");
    }
}