using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ServerGeneration;

/// <summary>
///     Members the authorization decorator can't implement, which make the contract unusable for [GenerateEndpoints].
/// </summary>
public class UnsupportedMemberTests {

    [Theory]
    [InlineData("int Count { get; }", "public int Count => 1;", "Count")]
    [InlineData("event System.EventHandler Changed;", "public event System.EventHandler? Changed { add { } remove { } }", "Changed")]
    [InlineData("static abstract int Make();", "public static int Make() => 1;", "Make")]
    public void ContractMemberOtherThanAnInstanceMethod_ReportsNTBC0003NamingTheMember(string member, string implementation, string name) {
        // Arrange
        var source = Source(member, implementation);

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        var diagnostic = result.GeneratorDiagnostics.Single(d => d.Id == "NTBC0003");
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("'Svc'").And.Contain($"'{name}' is not an instance method");
        result.GeneratedSources.Keys.Should().NotContain(k => k.Contains("Svc") || k == "NT.Blazor.Contracts.Server.g.cs");
    }

    [Fact]
    public void ContractWithDefaultAndStaticImplementations_StillMapsItsEndpoints() {
        // Arrange: members with a body are not something the decorator has to implement
        var source = Source("""
            int Twice(int value) => value * 2;
            static int Helper() => 1;
            """, "");

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        result.CompilationErrors.Should().BeEmpty();
        result.Source("NT.Blazor.Contracts.Server.g.cs").Should().Contain("\"/ok\"");
    }

    private static string Source(string member, string implementation) => $$"""
        namespace Demo.Unsupported
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IContract
            {
                [NTHttpGet("/ok")] Task<int> OkAsync();

                {{member}}
            }

            [GenerateEndpoints]
            public class Svc : IContract
            {
                public Task<int> OkAsync() => Task.FromResult(1);

                {{implementation}}
            }
        }
        """;
}