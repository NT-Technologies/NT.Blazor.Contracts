using AwesomeAssertions;
using Xunit;
using Http = NT.Blazor.Contracts.ContractHttp;

namespace NT.Blazor.Contracts.Tests.ContractHttp;

public class RequestTests {

    private interface IOrdersContract;

    [Theory]
    [InlineData("http://x/app/", "/api/a", "http://x/app/api/a")]
    [InlineData("http://x/app", "api/a", "http://x/app/api/a")]
    [InlineData("http://x/", "/api/a", "http://x/api/a")]
    [InlineData("http://x/app/?token=1", "/api/a?b=2", "http://x/app/api/a?b=2")]
    public void WithBaseAddress_KeepsTheBasePath(string baseAddress, string route, string expected) {
        // Arrange
        using var client = new HttpClient { BaseAddress = new Uri(baseAddress) };

        // Act
        using var request = Http.Request(client, "GET", route, typeof(IOrdersContract), "Get");

        // Assert
        request.RequestUri.Should().Be(new Uri(expected));
    }

    [Fact]
    public void WithoutBaseAddress_KeepsTheRouteAsGiven() {
        // Arrange
        using var client = new HttpClient();

        // Act
        using var request = Http.Request(client, "GET", "http://other/api/a", typeof(IOrdersContract), "Get");

        // Assert
        request.RequestUri.Should().Be(new Uri("http://other/api/a"));
    }

    [Fact]
    public void Method_IsTheRequestedHttpMethod() {
        // Arrange
        using var client = new HttpClient { BaseAddress = new Uri("http://x/") };

        // Act
        using var request = Http.Request(client, "PATCH", "a", typeof(IOrdersContract), "Update");

        // Assert
        request.Method.Should().Be(HttpMethod.Patch);
    }

    [Fact]
    public void Options_CarryTheContractAndMethodKeys() {
        // Arrange
        using var client = new HttpClient { BaseAddress = new Uri("http://x/") };

        // Act
        using var request = Http.Request(client, "GET", "a", typeof(IOrdersContract), "Get");

        // Assert
        request.Options.TryGetValue(Http.ContractKey, out var contract).Should().BeTrue();
        contract.Should().Be(typeof(IOrdersContract));
        request.Options.TryGetValue(Http.MethodKey, out var method).Should().BeTrue();
        method.Should().Be("Get");
    }
}