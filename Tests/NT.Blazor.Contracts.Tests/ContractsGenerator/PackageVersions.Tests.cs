using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ContractsGenerator;

/// <summary>
///     NTBC0018: the generator and NT.Blazor.Contracts.Abstractions ship in lockstep, so a project referencing another version of Abstractions is an error.
/// </summary>
public class PackageVersionsTests {
    private const string _abstractions = "NT.Blazor.Contracts.Abstractions";
    private const string _source = "namespace Demo.Versions { public class Item { } }";

    [Fact]
    public void AbstractionsOfAnotherVersion_ReportsNTBC0018Error() {
        // Arrange: an Abstractions assembly one version behind the generator
        var older = CSharpCompilation.Create(_abstractions, [CSharpSyntaxTree.ParseText("[assembly: System.Reflection.AssemblyVersion(\"0.9.0.0\")]", cancellationToken: TestContext.Current.CancellationToken)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)], new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)).ToMetadataReference();

        // Act
        var result = GeneratorHarness.RunReplacing(older, _abstractions, _source);

        // Assert
        var diagnostic = result.GeneratorDiagnostics.Should().ContainSingle(d => d.Id == "NTBC0018").Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("references version 0.9.0");
    }

    [Fact]
    public void AbstractionsOfTheSameVersion_ReportsNothing() {
        // Arrange: the harness references the Abstractions project built alongside the generator

        // Act
        var result = GeneratorHarness.Run(_source);

        // Assert
        result.GeneratorDiagnostics.Should().NotContain(d => d.Id == "NTBC0018");
    }
}