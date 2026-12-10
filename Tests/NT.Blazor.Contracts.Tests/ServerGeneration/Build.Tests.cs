using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ServerGeneration;

/// <summary>
///     Which [GenerateEndpoints] classes the server accepts, which contract it reads, and the errors it reports when it can't.
/// </summary>
public class BuildTests {

    [Theory]
    [InlineData("nested")]
    [InlineData("generic")]
    [InlineData("static")]
    [InlineData("abstract")]
    public void UnsupportedClass_ReportsNTBC0002AndGeneratesNothingForIt(string kind) {
        // Arrange
        var source = UnsupportedClassSource(kind);

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        var diagnostic = result.GeneratorDiagnostics.Single(d => d.Id == "NTBC0002");
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("'Svc'").And.Contain("cannot be nested, generic, static or abstract");
        result.GeneratedSources.Keys.Should().NotContain(k => k.Contains("Svc") || k == "NT.Blazor.Contracts.Server.g.cs");
    }

    [Theory]
    [InlineData("", "IPlain", "it implements no interface with HTTP attributes")]
    [InlineData("", "IA, IB", "it implements several interfaces with HTTP attributes; pass the contract explicitly")]
    [InlineData("typeof(IB)", "IA", "the class does not implement 'IB'")]
    [InlineData("typeof(Dto)", "IA", "'Dto' is not an interface")]
    public void ContractThatCannotBeResolved_ReportsNTBC0003WithReasonAndGeneratesNothingForIt(string argument, string interfaces, string reason) {
        // Arrange
        var source = ContractSource($"[GenerateEndpoints{(argument.Length == 0 ? "" : $"({argument})")}]", interfaces);

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        var diagnostic = result.GeneratorDiagnostics.Single(d => d.Id == "NTBC0003");
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("'Svc'").And.Contain(reason);
        result.GeneratedSources.Keys.Should().NotContain(k => k.Contains("Svc") || k == "NT.Blazor.Contracts.Server.g.cs");
    }

    [Fact]
    public void SeveralContractInterfacesWithExplicitContract_MapsOnlyThatContract() {
        // Arrange
        var source = ContractSource("[GenerateEndpoints(typeof(IB))]", "IA, IB");

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        result.CompilationErrors.Should().BeEmpty();
        result.Source("NT.Blazor.Contracts.Server.g.cs").Should().Contain("\"/b\"").And.NotContain("\"/a\"");
    }

    [Fact]
    public void InheritedContractInterfaces_UseTheMostDerivedOneAndMapEveryInheritedMethod() {
        // Arrange
        var source = ContractSource("[GenerateEndpoints]", "IDerived");

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        result.CompilationErrors.Should().BeEmpty();
        result.Source("NT.Blazor.Contracts.Server.g.cs").Should().Contain("\"/derived\"").And.Contain("\"/a\"");
    }

    [Fact]
    public void SynchronousContractMethod_ReportsNTBC0006NamingTheMethod() {
        // Arrange
        var source = SynchronousSource();

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        var diagnostics = result.GeneratorDiagnostics.Where(d => d.Id == "NTBC0006").ToList();
        diagnostics.Should().ContainSingle();
        diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostics[0].GetMessage().Should().Contain("'ISync.Count'").And.Contain("must return Task");
    }

    [Fact]
    public void VersionedContractWithoutAspVersioningReference_ReportsNTBC0012() {
        // Arrange & Act
        var result = GeneratorHarness.RunWithout("Asp.Versioning.Http", TestSources.Versions);

        // Assert
        var diagnostic = result.GeneratorDiagnostics.Single(d => d.Id == "NTBC0012");
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("'IThingRepository'").And.Contain("Asp.Versioning.Http");
    }

    [Fact]
    public void VersionedContractWithoutAspVersioningReference_StillCompilesAndMapsEndpointsUnversioned() {
        // Arrange & Act
        var result = GeneratorHarness.RunWithout("Asp.Versioning.Http", TestSources.Versions);

        // Assert
        result.CompilationErrors.Should().BeEmpty();
        var server = result.Source("NT.Blazor.Contracts.Server.g.cs");
        server.Should().Contain("\"/api/things/count\"").And.NotContain("NewVersionedApi").And.NotContain("ApiVersion(");
    }

    [Theory]
    [InlineData("[NTApiVersion(1.0)]", "[NTHttpGet(\"/v{version:apiVersion}/odd\"), NTApiVersionNeutral]")]
    [InlineData("[NTApiVersionNeutral]", "[NTHttpGet(\"/v{version:apiVersion}/odd\")]")]
    public void NeutralRouteWithVersionSegment_ReportsNTBC0013NamingTheMethod(string contractAttribute, string methodAttribute) {
        // Arrange
        var source = $$"""
            namespace Demo.Odd
            {
                using System.Threading.Tasks;
                using NT.Blazor.Contracts;

                {{contractAttribute}}
                public interface IOdd
                {
                    {{methodAttribute}} Task<int> NeutralAsync();
                }

                [GenerateEndpoints]
                public class Odd : IOdd
                {
                    public Task<int> NeutralAsync() => Task.FromResult(1);
                }
            }
            """;

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        var diagnostic = result.GeneratorDiagnostics.Single(d => d.Id == "NTBC0013");
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("IOdd.NeutralAsync");
    }

    internal static string SynchronousSource() => """
        namespace Demo.Sync
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            [NTAuthorize]
            public interface ISync
            {
                [NTHttpGet("/sync")] int Count();
                [NTHttpGet("/ok")] Task<int> OkAsync();
            }

            [GenerateEndpoints]
            public class Sync : ISync
            {
                public static int Calls;
                public int Count() { Calls++; return 1; }
                public Task<int> OkAsync() => Task.FromResult(1);
            }
        }
        """;

    private static string UnsupportedClassSource(string kind) {
        const string members = "public Task<int> GetAsync() => Task.FromResult(1);";
        var declaration = kind switch {
            "nested" => $"public class Outer {{ [GenerateEndpoints] public class Svc : IContract {{ {members} }} }}",
            "generic" => $"[GenerateEndpoints] public class Svc<T> : IContract {{ {members} }}",
            "static" => "[GenerateEndpoints] public static class Svc { }",
            _ => $"[GenerateEndpoints] public abstract class Svc : IContract {{ {members} }}",
        };

        return $$"""
            namespace Demo.Unsupported
            {
                using System.Threading.Tasks;
                using NT.Blazor.Contracts;

                public interface IContract { [NTHttpGet("/a")] Task<int> GetAsync(); }

                {{declaration}}
            }
            """;
    }

    private static string ContractSource(string attribute, string interfaces) => $$"""
        namespace Demo.Contracts
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public record Dto(int Id);

            public interface IPlain { Task<int> GetAsync(); }
            public interface IA { [NTHttpGet("/a")] Task<int> AAsync(); }
            public interface IB { [NTHttpGet("/b")] Task<int> BAsync(); }
            public interface IDerived : IA { [NTHttpGet("/derived")] Task<int> DerivedAsync(); }

            {{attribute}}
            public class Svc : {{interfaces}}
            {
                public Task<int> GetAsync() => Task.FromResult(1);
                public Task<int> AAsync() => Task.FromResult(1);
                public Task<int> BAsync() => Task.FromResult(1);
                public Task<int> DerivedAsync() => Task.FromResult(1);
            }
        }
        """;
}