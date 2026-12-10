using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Reflection;
using System.Text.Json;
using Xunit;

namespace NT.Blazor.Contracts.Tests.XmlDocs;

/// <summary>
///     How XML doc comments on a contract method read in the OpenAPI document: references become their short names, paragraphs stay apart, empty docs add nothing and unusable response codes are left out.
/// </summary>
public class TextTests {
    private static readonly Lazy<Assembly> _assembly = new(() => GeneratorHarness.CompileAndLoad("""
        namespace Demo.Docs
        {
            using System.Collections.Generic;
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IDocs
            {
                /// <summary>
                ///     Finds <see cref="IDocs.FindAsync(int)" /> in a <see cref="List{T}" />; <see langword="null" /> when missing, see <see href="https://example.test/docs" />.
                ///     <para>Looks up <paramref name="id" /> in <typeparamref name="T" />.</para>
                ///     <para>Second   paragraph.</para>
                /// </summary>
                /// <remarks>
                ///     Also <seealso cref="System.Int32" /> and <c>code</c> and <see cref="IDocs">the contract</see>.
                /// </remarks>
                /// <response code="99">Too low.</response>
                /// <response code="600">Too high.</response>
                /// <response code="abc">Not a number.</response>
                /// <response>No code.</response>
                /// <response code="409">Conflict.</response>
                [NTHttpGet("/docs/{id}")]
                Task<int> FindAsync(int id);

                /// <summary>   </summary>
                /// <remarks><para></para></remarks>
                [NTHttpGet("/docs/empty")]
                Task<int> EmptyAsync();
            }

            [GenerateEndpoints]
            public class Docs : IDocs
            {
                public Task<int> FindAsync(int id) => Task.FromResult(id);

                public Task<int> EmptyAsync() => Task.FromResult(0);
            }
        }
        """));

    [Theory]
    [InlineData("/docs/{id}", "summary", "Finds FindAsync in a List; null when missing, see https://example.test/docs.\n\nLooks up id in T.\n\nSecond paragraph.")]
    [InlineData("/docs/{id}", "description", "Also Int32 and code and the contract.")]
    [InlineData("/docs/{id}", "responses/409/description", "Conflict.")]
    public async Task DocComment_ReadsAsPlainText(string path, string pointer, string expected) {
        // Arrange
        using var document = await OpenApiDocumentAsync();

        // Act
        var text = Find(Operation(document, path), pointer);

        // Assert
        text!.Value.GetString().Should().Be(expected);
    }

    [Theory]
    [InlineData("summary")]
    [InlineData("description")]
    public async Task EmptyDocText_AddsNoOpenApiText(string pointer) {
        // Arrange
        using var document = await OpenApiDocumentAsync();

        // Act
        var text = Find(Operation(document, "/docs/empty"), pointer);

        // Assert
        text.Should().BeNull();
    }

    [Fact]
    public async Task ResponseCodesOutsideHttpStatusRange_AreNotDocumented() {
        // Arrange
        using var document = await OpenApiDocumentAsync();

        // Act
        var codes = Operation(document, "/docs/{id}").GetProperty("responses").EnumerateObject().Select(p => p.Name);

        // Assert: 99, 600, "abc" and a missing code are dropped
        codes.Order().Should().Equal("200", "409");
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

    private static JsonElement Operation(JsonDocument document, string path) => document.RootElement.GetProperty("paths").GetProperty(path).GetProperty("get");

    /// <summary>
    ///     Follows a /-separated path of property names. Null when a step is missing.
    /// </summary>
    private static JsonElement? Find(JsonElement element, string pointer) {
        foreach (var step in pointer.Split('/')) {
            if (!element.TryGetProperty(step, out element)) {
                return null;
            }
        }

        return element;
    }
}