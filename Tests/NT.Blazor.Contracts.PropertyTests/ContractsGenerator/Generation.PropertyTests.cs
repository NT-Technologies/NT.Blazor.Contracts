using Microsoft.CodeAnalysis;
using NT.Blazor.Contracts.Tests.Infrastructure;

namespace NT.Blazor.Contracts.PropertyTests.ContractsGenerator;

/// <summary>
///     Any contract made of supported shapes generates code that compiles without a warning, whatever its names, types, defaults, attributes and docs.
/// </summary>
public class GenerationPropertyTests {

    [Fact]
    public void ContractOfSupportedShapes_GeneratesCodeWithoutErrorsOrWarnings() =>
        ContractSources.Supported.Sample(source => {
            // Act
            var result = GeneratorHarness.Run(source);

            // Assert: consumers can treat warnings as errors, so a warning in generated code would break their build
            result.GeneratorDiagnostics.Should().BeEmpty();
            result.Compilation.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning).Select(d => $"{d.Id} {d.GetMessage()} in {d.Location.SourceTree?.GetText().Lines[d.Location.GetLineSpan().StartLinePosition.Line]}").Should().BeEmpty();
        }, print: source => source);
}