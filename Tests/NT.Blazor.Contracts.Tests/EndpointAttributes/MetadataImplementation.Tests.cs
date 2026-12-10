using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.EndpointAttributes;

/// <summary>
///     A contract method implemented by a base class from a referenced assembly: its attributes have no source to point at, but are read like any other.
/// </summary>
public class MetadataImplementationTests {
    private const string _library = """
        namespace Demo.BaseLib
        {
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Authorization;
            using Microsoft.AspNetCore.Http;

            public class AuditAttribute : Microsoft.AspNetCore.Mvc.Filters.ActionFilterAttribute { }

            public class BaseService
            {
                [Authorize, Audit, EndpointSummary("From the base class")]
                public Task<int> GetAsync() => Task.FromResult(1);
            }
        }
        """;

    private const string _app = """
        namespace Demo.App
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IContract
            {
                [NTHttpGet("/base")] Task<int> GetAsync();
            }

            [GenerateEndpoints]
            public class Svc : Demo.BaseLib.BaseService, IContract { }
        }
        """;

    [Theory]
    [InlineData("NTBC0008", "AuthorizeAttribute")]    // authorization belongs on the contract
    [InlineData("NTBC0016", "AuditAttribute")]        // an MVC filter has no endpoint equivalent
    public void InheritedImplementationWithIgnoredAttribute_IsReportedWithoutALocation(string id, string attribute) {
        // Arrange
        var (library, _) = GeneratorHarness.CompileLibrary(_library);

        // Act
        var result = GeneratorHarness.Run([library], [], _app);

        // Assert
        var diagnostic = result.GeneratorDiagnostics.Should().ContainSingle(d => d.Id == id).Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Warning);
        diagnostic.GetMessage().Should().Contain(attribute).And.Contain("'Svc.GetAsync'");
        diagnostic.Location.Should().Be(Location.None);
        result.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void InheritedImplementationWithEndpointMetadata_CarriesItToTheEndpoint() {
        // Arrange
        var (library, _) = GeneratorHarness.CompileLibrary(_library);

        // Act
        var result = GeneratorHarness.Run([library], [], _app);

        // Assert
        result.Source("NT.Blazor.Contracts.Server.g.cs").Should().Contain("WithMetadata(endpoint, new global::Microsoft.AspNetCore.Http.EndpointSummaryAttribute(\"From the base class\"))");
    }
}