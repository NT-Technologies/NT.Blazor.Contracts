using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ApiVersions;

/// <summary>
///     Versions Asp.Versioning rejects: NTBC0019, on the attribute, instead of a crashed generator, a request without its version or a server that fails at startup.
/// </summary>
public class InvalidTests {

    [Theory]
    [InlineData("\"2023-99-99\"", "2023-99-99")]         // not a date
    [InlineData("2023, 99, 99", "2023-99-99")]
    [InlineData("12023, 1, 1", "12023-01-01")]
    [InlineData("\"99999999999.0\"", "99999999999.0")]   // doesn't fit an int
    [InlineData("99999999999.0", "99999999999.0")]
    [InlineData("\"1.99999999999\"", "1.99999999999")]
    [InlineData("-1.0", "-1.0")]
    [InlineData("double.NaN", "NaN")]
    [InlineData("\"\"", "")]
    [InlineData("\"abc\"", "abc")]
    [InlineData("\"-beta\"", "-beta")]                   // a status alone
    [InlineData("\"1.0.0\"", "1.0.0")]
    [InlineData("\"1.\"", "1.")]
    [InlineData("\"2023-01-01.\"", "2023-01-01.")]
    [InlineData("\"2023-01-011\"", "2023-01-011")]       // no dot between the date and the number
    [InlineData("\"1.0-\"", "1.0-")]
    [InlineData("\"1.0-1\"", "1.0-1")]                   // a status starts with a letter
    [InlineData("\"1.0-be ta\"", "1.0-be ta")]
    [InlineData("1.0, \"be ta\"", "1.0-be ta")]
    [InlineData("\"1.0\\n\"", "1.0\n")]
    public void VersionAspVersioningRejects_ReportsNTBC0019NamingItAndTheContract(string arguments, string version) {
        // Arrange
        var source = Client($"[NTApiVersion({arguments})]", "");

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        var diagnostic = result.GeneratorDiagnostics.Should().ContainSingle().Subject;
        diagnostic.Id.Should().Be("NTBC0019");
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain($"'{version}'").And.Contain("'IThings'");
    }

    [Theory]
    [InlineData("\"1\"")]
    [InlineData("\"01.02\"")]
    [InlineData("\"2147483647.2147483647\"")]
    [InlineData("\"1-beta\"")]
    [InlineData("\"1.0-beta1\"")]
    [InlineData("\"1.0-beta.1\"")]
    [InlineData("\"1.0-beta..1\"")]
    [InlineData("\"2024-02-29\"")]
    [InlineData("\"2023-01-01.1\"")]
    [InlineData("\"2023-01-01.1.0-beta\"")]
    [InlineData("0.0")]
    [InlineData("1.0, \"beta\"")]
    [InlineData("2024, 2, 29, \"beta\"")]
    public void VersionAspVersioningAccepts_ReportsNothing(string arguments) {
        // Arrange
        var source = Client($"[NTApiVersion({arguments})]", "");

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
    }

    [Theory]
    [InlineData("[NTApiVersion(\"abc\")]")]
    [InlineData("[MapToApiVersion(\"abc\")]")]
    public void InvalidVersionOnAMethod_ReportsNTBC0019NamingTheMethod(string methodAttribute) {
        // Arrange
        var source = Client("[NTApiVersion(1.0)]", methodAttribute);

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        result.GeneratorDiagnostics.Should().ContainSingle(d => d.Id == "NTBC0019").Which.GetMessage().Should().Contain("'IThings.ListAsync'");
    }

    [Fact]
    public void InvalidVersion_IsReportedAtItsAttribute() {
        // Arrange
        var source = Client("[NTApiVersion(1.0), NTApiVersion(\"abc\")]", "");

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        var span = result.GeneratorDiagnostics.Should().ContainSingle().Which.Location.SourceSpan;
        source.Substring(span.Start, span.Length).Should().Be("NTApiVersion(\"abc\")");
    }

    [Fact]
    public void InvalidVersion_LeavesOtherContractsGenerated() {
        // Arrange
        const string other = """
            namespace Demo.Other
            {
                using System.Threading.Tasks;
                using NT.Blazor.Contracts;

                public interface IOther { [NTHttpGet("/api/other")] Task<string> ListAsync(); }

                [GenerateHttpClient]
                public partial class Other : IOther { }
            }
            """;

        // Act
        var result = GeneratorHarness.Run(Client("[NTApiVersion(\"2023-99-99\")]", ""), other);

        // Assert
        result.CompilationErrors.Should().BeEmpty();
        result.Source("Other.HttpClient.g.cs").Should().Contain("\"/api/other\"");
    }

    [Fact]
    public void ContractUsedByAClientAndAServer_ReportsNTBC0019Once() {
        // Arrange
        const string server = """
            namespace Demo.Versioned
            {
                using System.Threading.Tasks;
                using NT.Blazor.Contracts;

                [GenerateEndpoints]
                public class ThingsServer : IThings { public Task<string> ListAsync() => Task.FromResult(""); }
            }
            """;

        // Act
        var result = GeneratorHarness.Run(Client("[NTApiVersion(\"abc\")]", ""), server);

        // Assert
        result.GeneratorDiagnostics.Should().ContainSingle().Which.Id.Should().Be("NTBC0019");
    }

    [Fact]
    public void ContractInAReferencedProject_ReportsNTBC0019() {
        // Arrange
        var (shared, _) = GeneratorHarness.CompileLibrary("""
            namespace Demo.Shared
            {
                using System.Threading.Tasks;
                using NT.Blazor.Contracts;

                [NTApiVersion("abc")]
                public interface IThings { [NTHttpGet("/api/things")] Task<string> ListAsync(); }
            }
            """);

        // Act
        var result = GeneratorHarness.Run([shared], [], """
            namespace Demo.Client
            {
                [NT.Blazor.Contracts.GenerateHttpClient]
                public partial class Things : Demo.Shared.IThings { }
            }
            """);

        // Assert
        result.GeneratorDiagnostics.Should().ContainSingle().Which.Id.Should().Be("NTBC0019");
    }

    [Theory]
    [InlineData("[Stage(\"preview\")]")]
    [InlineData("[Stages(\"preview\", \"beta\")]")]
    public void CustomVersionAttributeWhoseArgumentIsNotAVersion_ReportsNothing(string interfaceAttribute) {
        // Arrange: only the attribute knows which version its argument stands for
        const string attribute = """
            namespace Demo.Versioned
            {
                [System.AttributeUsage(System.AttributeTargets.Interface)]
                public sealed class StageAttribute(string name) : Asp.Versioning.ApiVersionAttribute(name == "preview" ? 2.0 : 1.0) { }

                [System.AttributeUsage(System.AttributeTargets.Interface)]
                public sealed class StagesAttribute(params string[] names) : Asp.Versioning.ApiVersionAttribute(names.Length) { }
            }
            """;

        // Act
        var result = GeneratorHarness.Run(attribute, Client(interfaceAttribute, ""));

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
    }

    private static string Client(string interfaceAttributes, string methodAttributes) => $$"""
        namespace Demo.Versioned
        {
            using System.Threading.Tasks;
            using Asp.Versioning;
            using NT.Blazor.Contracts;

            {{interfaceAttributes}}
            public interface IThings
            {
                {{methodAttributes}}
                [NTHttpGet("/api/things")] Task<string> ListAsync();
            }

            [GenerateHttpClient]
            public partial class Things : IThings { }
        }
        """;
}