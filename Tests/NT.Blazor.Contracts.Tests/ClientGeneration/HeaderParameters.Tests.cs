using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Reflection;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ClientGeneration;

/// <summary>
///     [NTHeader("Name")] parameters: the generated client sends the value under that name and the generated endpoint reads it back from there.
/// </summary>
public class HeaderParametersTests {
    private static readonly Lazy<Assembly> _assembly = new(() => GeneratorHarness.CompileAndLoad("""
        namespace Demo.HeaderParameters
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IEcho
            {
                [NTHttpGet("/echo")]
                Task<string> EchoAsync([NTHeader("X-Tenant")] string tenant, [NTHeader("X-Retries")] int? retries = null);
            }

            [GenerateEndpoints]
            public class EchoService : IEcho
            {
                public Task<string> EchoAsync(string tenant, int? retries = null) => Task.FromResult($"{tenant}/{retries?.ToString() ?? "none"}");
            }

            [GenerateHttpClient]
            public partial class Echo : IEcho { }
        }
        """));

    [Theory]
    [InlineData(null, "acme/none")]
    [InlineData(3, "acme/3")]
    public async Task HeaderParameter_ReachesTheEndpointUnderItsExplicitName(int? retries, string expected) {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);
        var client = Activator.CreateInstance(_assembly.Value.GetType("Demo.HeaderParameters.Echo", throwOnError: true)!, TestHost.Client(app))!;

        // Act
        var echoed = await GeneratedCode.InvokeAsync(client, "EchoAsync", "acme", retries);

        // Assert
        echoed.Should().Be(expected);
    }

    [Fact]
    public async Task HeaderParameter_IsSentAsTheNamedRequestHeader() {
        // Arrange
        var handler = new RecordingHandler("\"x\"");
        var client = Activator.CreateInstance(_assembly.Value.GetType("Demo.HeaderParameters.Echo", throwOnError: true)!, new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") })!;

        // Act
        await GeneratedCode.InvokeAsync(client, "EchoAsync", "acme", 3);

        // Assert
        var request = handler.Requests.Single();
        request.Headers.GetValues("X-Tenant").Should().Equal("acme");
        request.Headers.GetValues("X-Retries").Should().Equal("3");
        request.RequestUri!.Query.Should().BeEmpty();
    }
}