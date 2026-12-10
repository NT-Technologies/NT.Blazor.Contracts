using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.ClientGeneration;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ApiVersions;

/// <summary>
///     Which API version a generated client call sends, observed as the request URL of the generated client.
/// </summary>
public class HighestTests {

    [Theory]
    [InlineData("[NTApiVersion(\"9.0\"), NTApiVersion(\"10.0\")]", "10.0")]
    [InlineData("[NTApiVersion(9.0), NTApiVersion(10.0)]", "10.0")]
    [InlineData("[NTApiVersion(\"1.9\"), NTApiVersion(\"1.10\")]", "1.10")]
    [InlineData("[NTApiVersion(\"2.0-beta\"), NTApiVersion(\"2.0\")]", "2.0")]
    [InlineData("[NTApiVersion(2023, 1, 1), NTApiVersion(2024, 6, 30)]", "2024-06-30")]
    public async Task InterfaceDeclaringSeveralVersions_SendsTheHighestComparedNumerically(string interfaceAttributes, string expected) {
        // Arrange
        var url = await RequestUrlAsync(interfaceAttributes, "", "/api/things");

        // Act & Assert
        url.Should().Be($"/api/things?api-version={expected}&q=abc");
    }

    [Theory]
    [InlineData("[MapToApiVersion(1.0)]", "1.0")]
    [InlineData("[MapToApiVersion(1.0), MapToApiVersion(1.5)]", "1.5")]
    [InlineData("[NTApiVersion(3.0)]", "3.0")]
    public async Task MethodDeclaringVersions_OverridesTheInterfaceVersions(string methodAttributes, string expected) {
        // Arrange
        var url = await RequestUrlAsync("[NTApiVersion(1.0), NTApiVersion(2.0)]", methodAttributes, "/api/things");

        // Act & Assert
        url.Should().Be($"/api/things?api-version={expected}&q=abc");
    }

    [Theory]
    [InlineData("")]
    [InlineData("[NTApiVersionNeutral]")]
    public async Task UnversionedOrNeutralInterface_SendsNoApiVersion(string interfaceAttributes) {
        // Arrange
        var url = await RequestUrlAsync(interfaceAttributes, "", "/api/things");

        // Act & Assert
        url.Should().Be("/api/things?q=abc");
    }

    internal static async Task<string> RequestUrlAsync(string interfaceAttributes, string methodAttributes, string route) {
        var assembly = GeneratorHarness.CompileAndLoad($$"""
            namespace Demo.Versioned
            {
                using System.Threading.Tasks;
                using Asp.Versioning;
                using NT.Blazor.Contracts;

                {{interfaceAttributes}}
                public interface IThings
                {
                    {{methodAttributes}}
                    [NTHttpGet("{{route}}")]
                    Task<string> ListAsync(string q);
                }

                [GenerateHttpClient]
                public partial class Things : IThings { }
            }
            """);
        var handler = new RecordingHandler("\"x\"");
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") };
        var client = Activator.CreateInstance(assembly.GetType("Demo.Versioned.Things", throwOnError: true)!, http)!;

        await GeneratedCode.InvokeAsync(client, "ListAsync", "abc");

        return handler.Requests.Single().RequestUri!.PathAndQuery;
    }
}