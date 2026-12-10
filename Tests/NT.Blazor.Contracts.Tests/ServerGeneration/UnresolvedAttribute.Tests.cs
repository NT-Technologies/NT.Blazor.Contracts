using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ServerGeneration;

/// <summary>
///     An attribute that does not resolve (a missing reference or a typo, while the code is being typed): the compiler reports it and the generator still maps the endpoints.
/// </summary>
public class UnresolvedAttributeTests {
    private const string _source = """
        namespace Demo.Unresolved
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            [Missing]
            public interface IContract
            {
                [NTHttpGet("/ok"), Missing]
                Task<int> OkAsync([Missing] int id);
            }

            [GenerateEndpoints, Missing]
            public class Svc : IContract
            {
                [Missing]
                public Task<int> OkAsync(int id) => Task.FromResult(id);
            }
        }
        """;

    [Fact]
    public void UnresolvedAttributes_OnlyTheCompilerReportsThem() {
        // Arrange & Act
        var result = GeneratorHarness.Run(_source);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        result.CompilationErrors.Select(e => e.Id).Should().OnlyContain(id => id == "CS0246");
    }

    [Fact]
    public void UnresolvedAttributes_DoNotStopTheEndpointFromBeingMapped() {
        // Arrange & Act
        var server = GeneratorHarness.Run(_source).Source("NT.Blazor.Contracts.Server.g.cs");

        // Assert
        server.Should().Contain("\"/ok\"");
    }
}