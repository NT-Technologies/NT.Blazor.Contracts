using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ClientGeneration;

/// <summary>
///     The partial class the client generator completes.
/// </summary>
public class EmitTests {

    [Fact]
    public async Task PrimaryConstructorWithHttpClient_SendsRequestsThroughThatHttpClient() {
        // Arrange
        var assembly = GeneratorHarness.CompileAndLoad(BuildTests.PrimarySource("string tenant, HttpClient http"));
        var handler = new RecordingHandler("5");
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") };
        var client = Activator.CreateInstance(assembly.GetType("Demo.Primary.Things", throwOnError: true)!, "contoso", http)!;

        // Act
        var result = await GeneratedCode.InvokeAsync(client, "GetAsync", 7);

        // Assert
        result.Should().Be(5);
        var request = handler.Requests.Should().ContainSingle().Subject;
        request.Method.Should().Be(HttpMethod.Get);
        request.RequestUri!.AbsoluteUri.Should().Be("https://example.test/things/7");
    }

    [Fact]
    public void PrimaryConstructorWithHttpClient_KeepsTheOtherDependenciesAndAddsNoSecondConstructor() {
        // Arrange
        var assembly = GeneratorHarness.CompileAndLoad(BuildTests.PrimarySource("string tenant, HttpClient http"));
        var type = assembly.GetType("Demo.Primary.Things", throwOnError: true)!;
        using var http = new HttpClient(new RecordingHandler());

        // Act
        var client = Activator.CreateInstance(type, "contoso", http)!;

        // Assert
        type.GetConstructors().Should().ContainSingle();
        type.GetProperty("Tenant")!.GetValue(client).Should().Be("contoso");
    }
}