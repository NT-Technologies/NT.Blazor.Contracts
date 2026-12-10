using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Reflection;
using System.Text.Json;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ContractsGenerator;

/// <summary>
///     XML docs on the contract reaching the endpoints and the OpenAPI document.
/// </summary>
public class OpenApiIntegrationTests {
    private static readonly Lazy<Assembly> _assembly = new(() => GeneratorHarness.CompileAndLoad(TestSources.Shared, TestSources.Server));

    [Fact]
    public void ReferencedProjectWithDocs_GeneratesWithoutDiagnosticsOrErrors() {
        // Arrange & Act
        var result = RunWithReferencedShared(withDocs: true);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        result.CompilationErrors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("WithSummary(endpoint, \"Gets one item.\")")]
    [InlineData("[global::System.ComponentModel.Description(\"The item id.\")]")]
    [InlineData("new global::Microsoft.AspNetCore.Mvc.ProducesResponseTypeAttribute(typeof(global::Microsoft.AspNetCore.Mvc.ProblemDetails), 404, \"application/problem+json\") { Description = \"No item with that id.\" }")]
    public void ReferencedProjectWithDocs_CarriesTheDocsToTheEndpoints(string expected) {
        // Arrange & Act: as in a real app, the contract is in Shared, which the server sees as an assembly plus Shared.xml
        var source = RunWithReferencedShared(withDocs: true).Source("NT.Blazor.Contracts.Server.g.cs");

        // Assert
        source.Should().Contain(expected);
    }

    [Fact]
    public void ReferencedProjectWithoutDocs_AddsNoSummaries() {
        // Arrange & Act
        var source = RunWithReferencedShared(withDocs: false).Source("NT.Blazor.Contracts.Server.g.cs");

        // Assert
        source.Should().NotContain("WithSummary");
    }

    [Theory]
    [InlineData("/api/my/{id}", "get", "summary", "Gets one item.")]
    [InlineData("/api/my/{id}", "get", "description", "Includes archived MyDto items.\n\nRead-only.")]
    [InlineData("/api/my/{id}", "get", "parameters/id/description", "The item id.")]
    [InlineData("/api/my/{id}", "get", "responses/200/description", "The item.")]
    [InlineData("/api/my/{id}", "get", "responses/404/description", "No item with that id.")]
    [InlineData("/api/my/count", "get", "parameters/q/description", "Text the items must contain.")] // [NTAliasAs("q")]: the description follows the parameter to its query name
    [InlineData("/api/my", "post", "summary", "Saves an item.")]
    [InlineData("/api/my", "post", "requestBody/description", "The item to save.")]
    [InlineData("/api/my", "post", "responses/201/description", "Created.")]
    public async Task ContractWithXmlDocs_DocumentsTheOperation(string path, string method, string pointer, string expected) {
        // Arrange & Act
        using var document = await OpenApiDocumentAsync();

        // Assert
        Find(Operation(document, path, method), pointer)!.Value.GetString().Should().Be(expected);
    }

    [Theory]
    [InlineData("responses/200/content/application~1json")]
    [InlineData("responses/404/content/application~1problem+json")]
    public async Task ContractResponse_DocumentsItsContentType(string pointer) {
        // Arrange & Act
        using var document = await OpenApiDocumentAsync();

        // Assert
        Find(Operation(document, "/api/my/{id}", "get"), pointer).Should().NotBeNull();
    }

    [Fact]
    public async Task MethodWithoutSummary_HasNoSummary() {
        // Arrange & Act
        using var document = await OpenApiDocumentAsync();

        // Assert
        Find(Operation(document, "/api/my/count", "get"), "summary").Should().BeNull();
    }

    private static GeneratorResult RunWithReferencedShared(bool withDocs) {
        var (shared, documentation) = GeneratorHarness.CompileLibrary(TestSources.Shared);
        return GeneratorHarness.Run([shared], withDocs ? [documentation] : [], TestSources.Server);
    }

    private static async Task<JsonDocument> OpenApiDocumentAsync() {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddAuthorization();
        builder.Services.AddOpenApi();
        GeneratorHarness.InvokeStatic(_assembly.Value, TestHost.ServerRegistration, "AddNTContracts", builder.Services);

        await using var app = builder.Build();
        app.MapOpenApi();
        GeneratorHarness.InvokeStatic(_assembly.Value, TestHost.ServerRegistration, "MapNTContracts", app);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return JsonDocument.Parse(await app.GetTestClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken));
    }

    private static JsonElement Operation(JsonDocument document, string path, string method) =>
        document.RootElement.GetProperty("paths").GetProperty(path).GetProperty(method);

    /// <summary>
    ///     Follows a /-separated path of property names (~1 stands for /); after "parameters", a segment names the parameter. Null when a step is missing.
    /// </summary>
    private static JsonElement? Find(JsonElement element, string pointer) {
        var steps = pointer.Split('/');
        for (var i = 0; i < steps.Length; i++) {
            var step = steps[i].Replace("~1", "/");
            if (!element.TryGetProperty(step, out element)) {
                return null;
            }

            if (step == "parameters") {
                var name = steps[++i];
                element = element.EnumerateArray().Single(p => p.GetProperty("name").GetString() == name);
            }
        }

        return element;
    }
}