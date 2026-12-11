using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Linq.Expressions;
using System.Net;
using System.Reflection;
using System.Runtime.Loader;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ClientGeneration;

/// <summary>
///     A client project (NTContractsGenerateClients, on by default in Blazor WebAssembly projects) gets a client for each contract it references,
///     without declaring a [GenerateHttpClient] class; declaring one replaces the default.
/// </summary>
public class DefaultsTests {
    private const string _library = """
        namespace Demo.Shared
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IBase { [NTHttpGet("/base")] Task<int> BaseAsync(); }
            public interface ICarrierRepository : IBase { [NTHttpGet("/carriers/{id}")] Task<string> GetAsync(int id); }
            public interface IOther { [NTHttpPost("/other")] Task PingAsync(); }
            internal interface IHidden { [NTHttpGet("/hidden")] Task<int> GetAsync(); }
            public interface IPlain { Task<int> GetAsync(); }
            public interface IGeneric<T> { [NTHttpGet("/generic")] Task<T> GetAsync(); }
        }
        """;

    private const string _customised = """
        namespace Demo.Client
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            [GenerateHttpClient]
            internal partial class Carriers : Demo.Shared.ICarrierRepository
            {
                public Task<string> GetAsync(int id) => Task.FromResult("custom");
            }
        }
        """;

    [Theory]
    [InlineData("ICarrierRepository", true)]
    [InlineData("IOther", true)]
    [InlineData("IBase", false)]    // a base of another contract, as with [GenerateHttpClient]
    [InlineData("IHidden", false)]  // not visible to the client project
    [InlineData("IPlain", false)]   // no routes, so not a contract
    [InlineData("IGeneric`1", false)]
    public void ClientProject_RegistersAClientForEachReferencedContract(string contract, bool registered) {
        // Arrange
        var client = GeneratorHarness.CompileAndLoadClientProject(_library);

        // Act
        var services = AddNTContracts(client, StubHandler.Returning(HttpStatusCode.OK));

        // Assert
        services.Any(d => d.ServiceType.Name == contract).Should().Be(registered);
    }

    [Fact]
    public async Task ClientProject_SendsTheContractsRequestsOverHttp() {
        // Arrange
        var handler = StubHandler.Returning(HttpStatusCode.OK, new StringContent("carrier"));
        var client = GeneratorHarness.CompileAndLoadClientProject(_library);
        using var provider = AddNTContracts(client, handler).BuildServiceProvider();

        // Act
        var result = await GetAsync(client, provider, 7);

        // Assert
        result.Should().Be("carrier");
        handler.Requests.Should().ContainSingle().Which.RequestUri.Should().Be(new Uri("https://example.test/carriers/7"));
    }

    [Fact]
    public async Task ContractWithGenerateHttpClientClass_IsServedByThatClass() {
        // Arrange
        var handler = StubHandler.Returning(HttpStatusCode.OK, new StringContent("carrier"));
        var client = GeneratorHarness.CompileAndLoadClientProject(_library, _customised);
        using var provider = AddNTContracts(client, handler).BuildServiceProvider();

        // Act
        var result = await GetAsync(client, provider, 7);

        // Assert
        result.Should().Be("custom");
        handler.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    public void ProjectThatIsNotAClientProject_GetsNoClients(string? generateClients) {
        // Arrange
        var (library, _) = GeneratorHarness.CompileLibrary(_library);
        var properties = generateClients is null ? new Dictionary<string, string>() : new Dictionary<string, string> { ["NTContractsGenerateClients"] = generateClients };

        // Act
        var result = GeneratorHarness.RunWithProperties(properties, [library]);

        // Assert
        result.GeneratedSources.Keys.Should().ContainSingle().Which.Should().Be("NT.Blazor.Contracts.Attributes.g.cs");
    }

    [Fact]
    public void ReferencedContractMethodWithoutRoute_ReportsNTBC0004WithoutALocation() {
        // Arrange
        var (library, _) = GeneratorHarness.CompileLibrary("""
            namespace Demo.Shared
            {
                using System.Threading.Tasks;
                using NT.Blazor.Contracts;

                public interface IMixed
                {
                    [NTHttpGet("/a")] Task<int> RoutedAsync();
                    Task<int> InProcessAsync();
                }
            }
            """);

        // Act
        var result = GeneratorHarness.RunWithProperties(new Dictionary<string, string> { ["NTContractsGenerateClients"] = "true" }, [library]);

        // Assert
        var diagnostic = result.GeneratorDiagnostics.Should().ContainSingle().Subject;
        diagnostic.Id.Should().Be("NTBC0004");
        diagnostic.GetMessage().Should().Contain("'IMixed.InProcessAsync'");
        diagnostic.Location.Should().Be(Location.None);
        result.CompilationErrors.Should().BeEmpty();
    }

    /// <summary>The client project's AddNTContracts, with every client sending to <paramref name="handler"/>.</summary>
    private static ServiceCollection AddNTContracts(Assembly client, StubHandler handler) {
        var optionsType = client.GetType("NT.Blazor.Contracts.NTContractsClientOptions", throwOnError: true)!;

        // options => { options.BaseAddress = ...; options.ConfigureHttpClient = b => b.ConfigurePrimaryHttpMessageHandler(() => handler); }
        var options = Expression.Parameter(optionsType);
        var configure = Expression.Lambda(
            typeof(Action<>).MakeGenericType(optionsType),
            Expression.Block(
                Expression.Assign(Expression.Property(options, "BaseAddress"), Expression.Constant(new Uri("https://example.test/"))),
                Expression.Assign(Expression.Property(options, "ConfigureHttpClient"),
                    Expression.Constant((Action<IHttpClientBuilder>)(b => b.ConfigurePrimaryHttpMessageHandler(() => handler))))),
            options).Compile();

        var services = new ServiceCollection();
        GeneratorHarness.InvokeStatic(client, "NT.Blazor.Contracts.NTContractsClientExtensions", "AddNTContracts", services, configure);
        return services;
    }

    /// <summary>Calls ICarrierRepository.GetAsync(id) on the client registered for it.</summary>
    private static Task<string> GetAsync(Assembly client, ServiceProvider provider, int id) {
        var contract = AssemblyLoadContext.GetLoadContext(client)!.Assemblies.Select(a => a.GetType("Demo.Shared.ICarrierRepository")).Single(t => t is not null)!;
        return (Task<string>)contract.GetMethod("GetAsync")!.Invoke(provider.GetRequiredService(contract), [id])!;
    }
}