using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ContractsGenerator;

public class RobustnessTests {
    private const string Head = "using System; using System.Collections.Generic; using System.Threading; using System.Threading.Tasks; using NT.Blazor.Contracts;\n";

    /// <summary>Runs the generator and asserts it reported nothing (no CS8785 from a throwing AddSource) and everything compiles.</summary>
    private static GeneratorResult RunClean(params string[] sources) {
        var result = GeneratorHarness.Run(sources);

        result.GeneratorDiagnostics.Should().BeEmpty();
        result.CompilationErrors.Should().BeEmpty();
        return result;
    }

    [Fact]
    public void TwoClosedGenericsOfOneContract_EmitsEveryFileOnce() {
        // Arrange
        const string source = Head + """
            namespace Demo {
                public interface IRepo<T> { [NTHttpGet("/a")] Task<T> GetAsync(); }
                [GenerateEndpoints] public class SA : IRepo<int> { public Task<int> GetAsync() => Task.FromResult(1); }
                [GenerateHttpClient] public partial class CA : IRepo<int> { }
                [GenerateHttpClient] public partial class CB : IRepo<string> { }
            }
            """;

        // Act
        var result = RunClean(source);

        // Assert
        result.GeneratedSources.Keys.Count(k => k.EndsWith(".Permissions.g.cs", StringComparison.Ordinal)).Should().Be(2);
    }

    [Fact]
    public void NestedContractsWithTheSameName_EmitsEveryFileOnce() {
        // Arrange
        const string source = Head + """
            namespace Demo {
                public class O1 { public interface IC { [NTHttpGet("/a")] Task<int> A(); } }
                public class O2 { public interface IC { [NTHttpGet("/b")] Task<int> B(); } }
                [GenerateEndpoints] public class S1 : O1.IC { public Task<int> A() => Task.FromResult(1); }
                [GenerateEndpoints] public class S2 : O2.IC { public Task<int> B() => Task.FromResult(1); }
            }
            """;

        // Act
        var result = RunClean(source);

        // Assert
        result.GeneratedSources.Keys.Count(k => k.EndsWith(".Permissions.g.cs", StringComparison.Ordinal)).Should().Be(2);
    }

    [Fact]
    public void NamespaceWithKeywordSegments_EmitsValidHintNames() {
        // Arrange
        const string source = Head + """
            namespace Demo.@event.@class {
                public interface IC { [NTHttpGet("/a")] Task<int> A(); }
                [GenerateEndpoints] public class S : IC { public Task<int> A() => Task.FromResult(1); }
                [GenerateHttpClient] public partial class C : IC { }
            }
            """;

        // Act
        var result = RunClean(source);

        // Assert
        result.GeneratedSources.Keys.Should().OnlyContain(k => !k.Contains('@'));
    }

    [Fact]
    public void ClientAttributeOnTwoPartsOfOneClass_EmitsTheClientOnce() {
        // Arrange
        const string first = Head + "namespace Demo { public interface IC { [NTHttpGet(\"/a\")] Task<int> A(); } [GenerateHttpClient] public partial class C : IC { } }";
        const string second = Head + "namespace Demo { [GenerateHttpClient] public partial class C { } }";

        // Act
        var result = GeneratorHarness.Run(first, second);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        result.GeneratedSources.Keys.Count(k => k.EndsWith(".HttpClient.g.cs", StringComparison.Ordinal)).Should().Be(1);
    }

    [Fact]
    public void EndpointsAttributeOnTwoPartsOfOneClass_EmitsTheDecoratorOnce() {
        // Arrange
        const string first = Head + "namespace Demo { public interface IC { [NTHttpGet(\"/a\")] Task<int> A(); } [GenerateEndpoints] public partial class S : IC { public Task<int> A() => Task.FromResult(1); } }";
        const string second = Head + "namespace Demo { [GenerateEndpoints] public partial class S { } }";

        // Act
        var result = GeneratorHarness.Run(first, second);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        result.GeneratedSources.Keys.Count(k => k.EndsWith(".Authorization.g.cs", StringComparison.Ordinal)).Should().Be(1);
    }

    [Fact]
    public void InternalContractImplementedByPublicClasses_Compiles() {
        // Arrange
        const string source = Head + """
            namespace Demo {
                internal interface IC { [NTHttpGet("/a")] Task<int> A(); }
                [GenerateEndpoints] public class S : IC { public Task<int> A() => Task.FromResult(1); }
                [GenerateHttpClient] public partial class C : IC { }
            }
            """;

        // Act
        var result = RunClean(source);

        // Assert
        result.Source("S.Authorization.g.cs").Should().Contain("internal sealed class SAuthorizationDecorator");
    }

    [Fact]
    public void ServerContractWithOutParameter_DecoratorKeepsTheParameterAndFailsClosed() {
        // Arrange
        const string source = Head + """
            namespace Demo {
                public interface IC { [NTHttpGet("/a")] Task<int> A(int x, out int y); }
                [GenerateEndpoints] public class S : IC { public Task<int> A(int x, out int y) { y = 0; return Task.FromResult(1); } }
            }
            """;

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        result.GeneratorDiagnostics.Should().ContainSingle(d => d.Id == "NTBC0005" && d.GetMessage().Contains("passed by reference"));
        result.CompilationErrors.Should().BeEmpty();
        result.Source("S.Authorization.g.cs").Should().Contain("A(int x, out int y) => throw");
    }

    [Fact]
    public void ServerContractWithProperty_ReportsNoContractInsteadOfBrokenDecorator() {
        // Arrange
        const string source = Head + """
            namespace Demo {
                public interface IC { string Name { get; } [NTHttpGet("/a")] Task<int> A(); }
                [GenerateEndpoints] public class S : IC { public string Name => ""; public Task<int> A() => Task.FromResult(1); }
            }
            """;

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        result.GeneratorDiagnostics.Should().ContainSingle(d => d.Id == "NTBC0003" && d.GetMessage().Contains("'Name'"));
        result.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void ServerContractWithStaticAbstractMember_ReportsNoContractInsteadOfBrokenDecorator() {
        // Arrange
        const string source = Head + """
            namespace Demo {
                public interface IC { static abstract int Sx(); [NTHttpGet("/a")] Task<int> A(); }
                [GenerateEndpoints] public class S : IC { public static int Sx() => 1; public Task<int> A() => Task.FromResult(1); }
            }
            """;

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        result.GeneratorDiagnostics.Should().ContainSingle(d => d.Id == "NTBC0003" && d.GetMessage().Contains("'Sx'"));
        result.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void ClientContractWithOutParameter_ThrowsNotSupportedAndReportsNtbc0004() {
        // Arrange
        const string source = Head + """
            namespace Demo {
                public interface IC { [NTHttpGet("/a")] Task<int> A(int x, out int y); }
                [GenerateHttpClient] public partial class C : IC { }
            }
            """;

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        result.GeneratorDiagnostics.Should().ContainSingle(d => d.Id == "NTBC0004" && d.GetMessage().Contains("passed by reference"));
        result.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void NonFiniteDefaultParameterValues_AreEmittedAsConstants() {
        // Arrange
        const string source = Head + """
            namespace Demo {
                public interface IC { [NTHttpGet("/a")] Task<int> A(double n = double.NaN, float p = float.PositiveInfinity, double m = double.NegativeInfinity); }
                [GenerateEndpoints] public class S : IC { public Task<int> A(double n = double.NaN, float p = float.PositiveInfinity, double m = double.NegativeInfinity) => Task.FromResult(1); }
                [GenerateHttpClient] public partial class C : IC { }
            }
            """;

        // Act
        var result = RunClean(source);

        // Assert
        result.Source("C.HttpClient.g.cs").Should().Contain("double n = (double)(double.NaN)").And.Contain("float p = (float)(float.PositiveInfinity)");
    }

    [Fact]
    public void RouteConstraintWithEscapedBraces_ReplacesTheWholePlaceholder() {
        // Arrange
        const string source = Head + """
            namespace Demo {
                public interface IC { [NTHttpGet("/a/{id:regex(^\\d{{2}}$)}/x")] Task<int> A(string id); }
                [GenerateHttpClient] public partial class C : IC { }
            }
            """;

        // Act
        var result = RunClean(source);

        // Assert
        result.Source("C.HttpClient.g.cs").Should().Contain("\"/a/\" + global::NT.Blazor.Contracts.ContractHttp.Segment(id) + \"/x\"");
    }

    [Fact]
    public void GenericMethodWithStructConstraint_Compiles() {
        // Arrange
        const string source = Head + """
            namespace Demo {
                public interface IC { [NTHttpPost("/g")] Task<T?> G<T>(T? x) where T : struct; }
                [GenerateEndpoints] public class S : IC { public Task<T?> G<T>(T? x) where T : struct => Task.FromResult(x); }
                [GenerateHttpClient] public partial class C : IC { }
            }
            """;

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        result.CompilationErrors.Should().BeEmpty();
        result.GeneratorDiagnostics.Should().NotContain(d => d.Id.StartsWith("CS"));
    }
}