using AwesomeAssertions;
using Xunit;
using Http = NT.Blazor.Contracts.ContractHttp;

namespace NT.Blazor.Contracts.Tests.ContractHttp;

public class HeaderTests {

    [Theory]
    [InlineData("a\r\nX-Other: 1")]
    [InlineData("a\nX-Other: 1")]
    [InlineData("a\rb")]
    [InlineData("a\0b")]
    public void ValueWithALineBreakOrNull_ThrowsWithoutAddingTheHeader(string value) {
        // Arrange: HttpClient would write the line break as it is, so the value could add headers of its own
        using var request = new HttpRequestMessage();

        // Act
        var act = () => Http.Header(request, "X-Token", value);

        // Assert
        act.Should().Throw<ArgumentException>().WithParameterName("value").WithMessage("*'X-Token'*");
        request.Headers.Should().BeEmpty();
    }
}