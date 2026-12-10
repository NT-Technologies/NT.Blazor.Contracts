using AwesomeAssertions;
using System.Net;
using Xunit;
using ContractExc = NT.Blazor.Contracts.ContractException;

namespace NT.Blazor.Contracts.Tests.ContractExceptions;

public class ConstructorTests {

    [Fact]
    public void WithReasonPhrase_MessageUsesIt() {
        // Arrange / Act
        var exception = new ContractExc(HttpMethod.Get, new Uri("http://x/a"), HttpStatusCode.Gone, "Long Gone", "body");

        // Assert
        exception.Message.Should().Be("GET http://x/a returned 410 (Long Gone).");
        exception.ReasonPhrase.Should().Be("Long Gone");
    }

    [Fact]
    public void WithoutReasonPhrase_MessageUsesTheStatusName() {
        // Arrange / Act
        var exception = new ContractExc(HttpMethod.Delete, new Uri("http://x/a"), HttpStatusCode.Gone, null, null);

        // Assert
        exception.Message.Should().Be("DELETE http://x/a returned 410 (Gone).");
        exception.Content.Should().BeNull();
    }
}