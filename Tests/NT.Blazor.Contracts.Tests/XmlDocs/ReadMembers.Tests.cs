using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.XmlDocs;

/// <summary>
///     The documentation file of a referenced project: one the generator can't use leaves the endpoints undocumented, without a diagnostic, rather than failing the build.
/// </summary>
public class ReadMembersTests {
    private const string _shared = """
        namespace Demo.Shared
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IDocs
            {
                /// <summary>Gets one.</summary>
                [NTHttpGet("/docs/one")] Task<int> OneAsync();
            }
        }
        """;

    private const string _server = """
        namespace Demo.Server
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            [GenerateEndpoints]
            public class Docs : Demo.Shared.IDocs
            {
                public Task<int> OneAsync() => Task.FromResult(1);
            }
        }
        """;

    [Fact]
    public void DocumentationFile_DocumentsTheReferencedContractMethod() {
        // Arrange
        var (shared, documentation) = GeneratorHarness.CompileLibrary(_shared);

        // Act
        var result = GeneratorHarness.Run([shared], [documentation], _server);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        result.Source("NT.Blazor.Contracts.Server.g.cs").Should().Contain("WithSummary(endpoint, \"Gets one.\")");
    }

    [Theory]
    [InlineData(null)]                                                                                  // a file with no text
    [InlineData("<doc><assembly><name>Shared</name></assembly></doc>")]                                 // no members
    [InlineData("<other><members><member name=\"M:Demo.Shared.IDocs.OneAsync\"><summary>Gets one.</summary></member></members></other>")] // not a doc file
    [InlineData("<doc><members><member><summary>Gets one.</summary></member></members></doc>")]         // a member with no name
    [InlineData("<doc><members><member name=\"P:Demo.Shared.IDocs.One\"><summary>Gets one.</summary></member></members></doc>")] // not a method
    [InlineData("<doc><members><member name=\"M:Demo.Shared.IDocs.OneAsync\"><summary>Gets one.")]      // malformed
    public void UnusableDocumentationFile_LeavesTheEndpointUndocumented(string? xml) {
        // Arrange
        var (shared, _) = GeneratorHarness.CompileLibrary(_shared);

        // Act
        var result = GeneratorHarness.Run([shared], [new Documentation(xml)], _server);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        result.CompilationErrors.Should().BeEmpty();
        var server = result.Source("NT.Blazor.Contracts.Server.g.cs");
        server.Should().Contain("\"/docs/one\"").And.NotContain("WithSummary");
    }

    private sealed class Documentation(string? _xml) : AdditionalText {
        public override string Path => "Shared.xml";

        public override SourceText? GetText(CancellationToken cancellationToken = default) => _xml is null ? null : SourceText.From(_xml);
    }
}