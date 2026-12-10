using AwesomeAssertions;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ContractAuthorizer;

public class CreateExceptionTests {

    [Fact]
    public void Forbidden_SaysTheUserIsNotAuthorized() {
        // Arrange / Act
        var exception = ContractAuthorizerExtensions.CreateException(ContractAccess.Forbidden);

        // Assert
        exception.Message.Should().Be("The current user is not authorized to perform this operation.");
    }

    [Fact]
    public void Unauthenticated_SaysAuthenticationIsRequired() {
        // Arrange / Act
        var exception = ContractAuthorizerExtensions.CreateException(ContractAccess.Unauthenticated);

        // Assert
        exception.Message.Should().Be("Authentication is required to perform this operation.");
    }
}