using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ClientGeneration;

/// <summary>
///     Which [GenerateHttpClient] classes the client accepts, which contract it reads, and the errors it reports when it can't.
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
        result.GeneratedSources.Keys.Should().NotContain(k => k.Contains("Svc") || k == "NT.Blazor.Contracts.Client.g.cs");
    }

    [Theory]
    [InlineData("", "IPlain", "it implements no interface with HTTP attributes")]
    [InlineData("", "IA, IB", "it implements several interfaces with HTTP attributes; pass the contract explicitly")]
    [InlineData("typeof(IB)", "IA", "the class does not implement 'IB'")]
    [InlineData("typeof(Dto)", "IA", "'Dto' is not an interface")]
    public void ContractThatCannotBeResolved_ReportsNTBC0003WithReasonAndGeneratesNothingForIt(string argument, string interfaces, string reason) {
        // Arrange
        var source = ContractSource($"[GenerateHttpClient{(argument.Length == 0 ? "" : $"({argument})")}]", interfaces, "");

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        var diagnostic = result.GeneratorDiagnostics.Single(d => d.Id == "NTBC0003");
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("'Svc'").And.Contain(reason);
        result.GeneratedSources.Keys.Should().NotContain(k => k.Contains("Svc") || k == "NT.Blazor.Contracts.Client.g.cs");
    }

    [Fact]
    public void SeveralContractInterfacesWithExplicitContract_SendsOnlyThatContract() {
        // Arrange
        var source = ContractSource("[GenerateHttpClient(typeof(IB))]", "IA, IB", "public Task<int> AAsync() => Task.FromResult(1);");

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        result.CompilationErrors.Should().BeEmpty();
        result.Source("Svc.HttpClient.g.cs").Should().Contain("\"/b\"").And.NotContain("\"/a\"");
    }

    [Fact]
    public void InheritedContractInterfaces_UseTheMostDerivedOneAndSendEveryInheritedMethod() {
        // Arrange
        var source = ContractSource("[GenerateHttpClient]", "IDerived", "");

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        result.CompilationErrors.Should().BeEmpty();
        result.Source("Svc.HttpClient.g.cs").Should().Contain("\"/derived\"").And.Contain("\"/a\"");
    }

    [Fact]
    public void PrimaryConstructorWithoutHttpClient_ReportsNTBC0015NamingTheClass() {
        // Arrange
        var source = PrimarySource("string tenant");

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        var diagnostics = result.GeneratorDiagnostics.Where(d => d.Id == "NTBC0015").ToList();
        diagnostics.Should().ContainSingle();
        diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostics[0].GetMessage().Should().Contain("'Things'").And.Contain("HttpClient parameter");
    }

    [Fact]
    public void PrimaryConstructorWithHttpClient_ReportsNoDiagnosticsAndCompiles() {
        // Arrange
        var source = PrimarySource("string tenant, HttpClient http");

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        result.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public async Task MethodReturningHttpResponseMessage_ReturnsBeforeTheBodyArrives() {
        // Arrange: a body that never ends, so a client that buffered it would only return when the timeout cancels the call
        var source = """
            namespace Demo.Download
            {
                using System.Net.Http;
                using System.Threading;
                using System.Threading.Tasks;
                using NT.Blazor.Contracts;

                public interface IDownloads
                {
                    [NTHttpGet("/download")] Task<HttpResponseMessage> DownloadAsync(CancellationToken cancellationToken);
                }

                [GenerateHttpClient]
                public partial class Downloads : IDownloads { }
            }
            """;
        var assembly = GeneratorHarness.CompileAndLoad(source);
        var body = new System.IO.Pipelines.Pipe();
        var handler = StubHandler.Returning(() => new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StubHandler.TrackedContent(body.Reader.AsStream(), "application/octet-stream") });
        var client = Activator.CreateInstance(assembly.GetType("Demo.Download.Downloads", throwOnError: true)!, handler.CreateClient("https://example.test/"))!;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));

        // Act
        using var response = (HttpResponseMessage)(await GeneratedCode.InvokeAsync(client, "DownloadAsync", timeout.Token))!;

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
    }

    internal static string PrimarySource(string parameters) => $$"""
        namespace Demo.Primary
        {
            using System.Net.Http;
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IThings
            {
                [NTHttpGet("/things/{id}")] Task<int> GetAsync(int id);
            }

            [GenerateHttpClient]
            public partial class Things({{parameters}}) : IThings
            {
                public string Tenant => tenant;
            }
        }
        """;

    private static string UnsupportedClassSource(string kind) {
        var declaration = kind switch {
            "nested" => "public class Outer { [GenerateHttpClient] public partial class Svc : IContract { } }",
            "generic" => "[GenerateHttpClient] public partial class Svc<T> : IContract { }",
            "static" => "[GenerateHttpClient] public static partial class Svc { }",
            _ => "[GenerateHttpClient] public abstract partial class Svc : IContract { }",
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

    private static string ContractSource(string attribute, string interfaces, string members) => $$"""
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
            public partial class Svc : {{interfaces}}
            {
                {{members}}
            }
        }
        """;
}