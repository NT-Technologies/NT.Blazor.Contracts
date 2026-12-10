using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ServerGeneration;

/// <summary>
///     A class that does not implement every contract method yet, as while the code is being typed: the compiler reports what is missing and the generator neither fails nor adds noise.
/// </summary>
public class MissingImplementationTests {
    private const string _source = """
        namespace Demo.Incomplete
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IContract
            {
                [NTHttpGet("/done")] Task<int> DoneAsync();
                [NTHttpGet("/todo")] Task<int> TodoAsync();
            }

            [GenerateEndpoints]
            public class Svc : IContract
            {
                public Task<int> DoneAsync() => Task.FromResult(1);
            }
        }
        """;

    [Fact]
    public void ContractMethodWithoutAnImplementation_OnlyTheCompilerReportsIt() {
        // Arrange & Act
        var result = GeneratorHarness.Run(_source);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        result.CompilationErrors.Select(e => e.Id).Should().OnlyContain(id => id == "CS0535");
    }

    [Fact]
    public void ContractMethodWithoutAnImplementation_StillMapsEveryEndpoint() {
        // Arrange & Act
        var server = GeneratorHarness.Run(_source).Source("NT.Blazor.Contracts.Server.g.cs");

        // Assert
        server.Should().Contain("\"/done\"").And.Contain("\"/todo\"");
    }
}