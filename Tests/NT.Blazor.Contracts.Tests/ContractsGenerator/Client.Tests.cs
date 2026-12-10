using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ContractsGenerator;

/// <summary>
///     The generated HTTP client: what it forwards, the constructor it adds, its registration, and the diagnostics for classes and methods it can't serve.
/// </summary>
public class ClientTests {
    private static readonly Lazy<Assembly> _assembly = new(() => GeneratorHarness.CompileAndLoad(TestSources.Shared, TestSources.Client));
    private static readonly Lazy<GeneratorResult> _result = new(() => GeneratorHarness.Run(TestSources.Shared, TestSources.Client));
    private static readonly Uri _baseAddress = new("https://example.test/");

    private const string _unsendable = """
        namespace Demo.Unsendable
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IUnsendable
            {
                [NTHttpGet("/things/{missing}")] Task<int> MissingAsync();
                [NTHttpGet("/things/{*rest}")] Task<int> RestAsync(string rest);
                [NTHttpGet("/things/count")] int Count();
                [NTHttpGet("/things/file")] Task<int> FileAsync([NTFile(ContentType = nameof(type))] System.IO.Stream file, string type);
                [NTHttpPost("/things/untyped")] Task<int> UntypedAsync(System.IO.Stream file);
                [NTHttpPost("/things/mismatched")] Task<int> MismatchedAsync([NTFile(ContentType = nameof(type))] System.IO.Stream[] files, string type);
                [NTHttpPost("/things/wrapped")] Task<int> WrappedAsync(Upload[] uploads);
            }

            public record Upload(string Name, System.IO.Stream Content);

            [GenerateHttpClient]
            public partial class Unsendable : IUnsendable
            {
            }
        }
        """;

    private const string _overloads = """
        namespace Demo.Overloads
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            [NTAuthorize]
            public interface IOverloadRepository
            {
                [NTHttpGet("/a/{id}")] Task<int> FindAsync(int id);
                [NTHttpGet("/a")] Task<int> FindAsync(string name);
                [NTHttpDelete("/a/{id}")] Task RemoveAsync(int id);
                [NTHttpDelete("/a"), NTAuthorize(Policy = "Admin")] Task RemoveAsync(string name);
            }

            [GenerateHttpClient]
            public partial class OverloadRepository : IOverloadRepository
            {
            }
        }
        """;

    private const string _unnamedFile = """
        namespace Demo.Unnamed
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IUnnamed
            {
                [NTHttpPost("/things/import")] Task ImportAsync([NTFile(ContentType = nameof(type))] System.IO.Stream file, string type);
            }

            [GenerateHttpClient]
            public partial class Unnamed : IUnnamed
            {
            }
        }
        """;

    public static TheoryData<string, string> UnsendableMethods => new() {
        { "IUnsendable.MissingAsync", "route placeholder '{missing}' has no matching parameter" },
        { "IUnsendable.RestAsync", "catch-all route parameters are not supported" },
        { "IUnsendable.Count", "it must return Task or ValueTask" },
        { "IUnsendable.FileAsync", "file parameters need POST, PUT or PATCH" },
        { "IUnsendable.UntypedAsync", "ContentType = nameof" },
        { "IUnsendable.MismatchedAsync", "collections of strings" },
        { "IUnsendable.WrappedAsync", "implement this method yourself" },
    };

    [Fact]
    public void AddNTContracts_AppliesTheConfiguredBaseAddress() {
        // Arrange
        var (services, builders) = AddNTContracts();
        using var provider = services.BuildServiceProvider();

        // Act
        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(builders.Should().ContainSingle().Subject.Name);

        // Assert
        client.BaseAddress.Should().Be(_baseAddress);
    }

    [Fact]
    public void AddNTContracts_RegistersEveryClientContract() {
        // Arrange & Act
        var (services, _) = AddNTContracts();

        // Assert
        services.Should().Contain(d => d.ServiceType.FullName == "Demo.Shared.IMyRepository");
    }

    [Fact]
    public void AddNTContracts_RegistersTheContractAuthorizer() {
        // Arrange & Act
        var (services, _) = AddNTContracts();

        // Assert
        services.Should().Contain(d => d.ServiceType == typeof(IContractAuthorizer<>));
    }

    [Fact]
    public void ClientProjectWithAuthorizedContract_GetsPermissionChecks() {
        // Arrange & Act
        var permissions = _assembly.Value.GetType("Demo.Shared.MyRepositoryPermissions", throwOnError: true)!;

        // Assert
        permissions.GetMethod("CanSaveAsync").Should().NotBeNull();
    }

    [Fact]
    public void BlazorClient_RegistersTheAntiforgeryHandler() {
        // Arrange & Act
        var result = _result.Value;

        // Assert
        result.CompilationErrors.Should().BeEmpty();
        result.Source("NT.Blazor.Contracts.Client.g.cs").Should()
            .Contain("internal sealed class ContractAntiforgeryHandler").And
            .Contain("AddHttpMessageHandler(client, provider => new global::NT.Blazor.Contracts.ContractAntiforgeryHandler(");
    }

    [Fact]
    public void ClientWithoutBlazor_CompilesWithoutTheAntiforgeryHandler() {
        // Arrange & Act
        var result = GeneratorHarness.RunWithout("Microsoft.AspNetCore.Components.Web", TestSources.Shared, TestSources.Client);

        // Assert
        result.CompilationErrors.Should().BeEmpty();
        result.Source("NT.Blazor.Contracts.Client.g.cs").Should().NotContain("Antiforgery");
    }

    [Fact]
    public void ValidClient_GeneratesWithoutDiagnosticsOrErrors() {
        // Arrange & Act
        var result = _result.Value;

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        result.CompilationErrors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("GetAsync(int id, global::System.Threading.CancellationToken cancellationToken)")]
    [InlineData("SearchAsync(")]
    [InlineData("CountAsync(")]
    [InlineData("DeleteAsync(")]
    public void MethodNotImplemented_IsForwardedToTheTransport(string signature) {
        // Arrange & Act
        var source = _result.Value.Source("MyRepository.HttpClient.g.cs");

        // Assert
        source.Should().Contain(signature);
    }

    [Fact]
    public void MethodImplemented_IsNotForwarded() {
        // Arrange & Act
        var source = _result.Value.Source("MyRepository.HttpClient.g.cs");

        // Assert
        source.Should().NotContain("public global::System.Threading.Tasks.Task<global::Demo.Shared.MyDto> SaveAsync(");
    }

    [Fact]
    public void MethodImplemented_IsStillDeclaredOnTheTransport() {
        // Arrange & Act
        var source = _result.Value.Source("MyRepository.HttpClient.g.cs");

        // Assert
        source.Should().Contain("public global::System.Threading.Tasks.Task<global::NT.Blazor.Contracts.IContractResponse<global::Demo.Shared.MyDto>> SaveAsync(");
    }

    [Fact]
    public void GeneratedClient_DoesNotReferenceRefit() {
        // Arrange & Act
        var source = _result.Value.Source("MyRepository.HttpClient.g.cs");

        // Assert
        source.Should().NotContain("Refit");
    }

    [Fact]
    public void ClassWithoutConstructor_GetsAnHttpClientConstructor() {
        // Arrange & Act
        var source = _result.Value.Source("MyRepository.HttpClient.g.cs");

        // Assert
        source.Should().Contain("public MyRepository(global::System.Net.Http.HttpClient httpClient)");
    }

    [Fact]
    public void ClassWithConstructor_GetsNoGeneratedConstructor() {
        // Arrange
        const string client = """
            namespace Demo.Client
            {
                using System.Net.Http;
                using Demo.Shared;
                using NT.Blazor.Contracts;

                [GenerateHttpClient]
                public partial class MyRepository : IMyRepository
                {
                    public MyRepository(HttpClient httpClient) => _api = CreateApi(httpClient);
                }
            }
            """;

        // Act
        var result = GeneratorHarness.Run(TestSources.Shared, client);

        // Assert
        result.CompilationErrors.Should().BeEmpty();
        result.Source("MyRepository.HttpClient.g.cs").Should().NotContain("public MyRepository(");
    }

    [Fact]
    public void ClassNotPartial_ReportsNTBC0001Error() {
        // Arrange
        const string client = """
            namespace Demo.Client
            {
                [NT.Blazor.Contracts.GenerateHttpClient]
                public class MyRepository : Demo.Shared.IMyRepository
                {
                }
            }
            """;

        // Act
        var result = GeneratorHarness.Run(TestSources.Shared, client);

        // Assert
        result.GeneratorDiagnostics.Should().Contain(d => d.Id == "NTBC0001" && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void OverloadsWithMatchingRules_ShareOnePermissionCheck() {
        // Arrange & Act
        var permissions = GeneratorHarness.Run(_overloads).Source("IOverloadRepository.Permissions.g.cs");

        // Assert
        Regex.Matches(permissions, @"CanFindAsync\(").Should().ContainSingle();
    }

    [Fact]
    public void OverloadsWithDifferentRules_GetNoPermissionCheck() {
        // Arrange & Act
        var permissions = GeneratorHarness.Run(_overloads).Source("IOverloadRepository.Permissions.g.cs");

        // Assert
        permissions.Should().NotContain("CanRemoveAsync");
    }

    [Fact]
    public void OverloadsWithDifferentRules_ReportNTBC0009AndStillCompile() {
        // Arrange & Act
        var result = GeneratorHarness.Run(_overloads);

        // Assert
        result.GeneratorDiagnostics.Should().Contain(d => d.Id == "NTBC0009" && d.GetMessage().Contains("IOverloadRepository.RemoveAsync"));
        result.CompilationErrors.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(UnsendableMethods))]
    public void MethodTheClientCannotSend_ReportsNTBC0004WithReason(string method, string reason) {
        // Arrange & Act
        var result = GeneratorHarness.Run(_unsendable);

        // Assert
        result.GeneratorDiagnostics.Should().Contain(d => d.Id == "NTBC0004" && d.GetMessage().Contains(method) && d.GetMessage().Contains(reason));
    }

    [Fact]
    public void MethodsTheClientCannotSend_StillCompile() {
        // Arrange & Act
        var result = GeneratorHarness.Run(_unsendable);

        // Assert
        result.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void FileWithoutFileName_ReportsNTBC0014Warning() {
        // Arrange & Act
        var result = GeneratorHarness.Run(_unnamedFile);

        // Assert
        result.GeneratorDiagnostics.Should().Contain(d => d.Id == "NTBC0014" && d.Severity == DiagnosticSeverity.Warning && d.GetMessage().Contains("'file'"));
    }

    [Fact]
    public void FileWithoutFileName_IsStillSent() {
        // Arrange & Act
        var result = GeneratorHarness.Run(_unnamedFile);

        // Assert
        result.GeneratorDiagnostics.Should().NotContain(d => d.Id == "NTBC0004");
        result.CompilationErrors.Should().BeEmpty();
    }

    /// <summary>Calls the generated AddNTContracts with a base address, collecting the client builders it configures.</summary>
    private static (ServiceCollection Services, List<IHttpClientBuilder> Builders) AddNTContracts() {
        var optionsType = _assembly.Value.GetType("NT.Blazor.Contracts.NTContractsClientOptions", throwOnError: true)!;
        var builders = new List<IHttpClientBuilder>();

        // options => { options.BaseAddress = _baseAddress; options.ConfigureHttpClient = builders.Add; }
        var options = Expression.Parameter(optionsType);
        var configure = Expression.Lambda(
            typeof(Action<>).MakeGenericType(optionsType),
            Expression.Block(
                Expression.Assign(Expression.Property(options, "BaseAddress"), Expression.Constant(_baseAddress)),
                Expression.Assign(Expression.Property(options, "ConfigureHttpClient"), Expression.Constant((Action<IHttpClientBuilder>)builders.Add))),
            options).Compile();

        var services = new ServiceCollection();
        GeneratorHarness.InvokeStatic(_assembly.Value, "NT.Blazor.Contracts.NTContractsClientExtensions", "AddNTContracts", services, configure);
        return (services, builders);
    }
}