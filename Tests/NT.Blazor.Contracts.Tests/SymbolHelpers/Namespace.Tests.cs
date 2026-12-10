using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using NT.Blazor.Contracts.Tests.ClientGeneration;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Reflection;
using Xunit;

namespace NT.Blazor.Contracts.Tests.SymbolHelpers;

/// <summary>
///     Contracts, endpoints and clients declared outside any namespace.
/// </summary>
public class NamespaceTests {
    private const string _source = """
        using System.Threading.Tasks;
        using NT.Blazor.Contracts;

        [NTAuthorize]
        public interface IGlobalRepository
        {
            [NTHttpGet("/global/{id}")]
            Task<string> GetAsync(int id);
        }

        [GenerateEndpoints]
        public class GlobalRepository : IGlobalRepository
        {
            public Task<string> GetAsync(int id) => Task.FromResult("item " + id);
        }

        [GenerateHttpClient]
        public partial class GlobalClient : IGlobalRepository { }
        """;

    private static readonly Lazy<Assembly> _assembly = new(() => GeneratorHarness.CompileAndLoad(_source));

    [Fact]
    public async Task GlobalNamespaceContract_ServesTheGeneratedClientThroughTheGeneratedEndpoint() {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);
        var client = Activator.CreateInstance(_assembly.Value.GetType("GlobalClient", throwOnError: true)!, TestHost.Client(app, "ann"))!;

        // Act
        var item = await GeneratedCode.InvokeAsync(client, "GetAsync", 3);

        // Assert
        item.Should().Be("item 3");
    }

    [Fact]
    public void GlobalNamespaceContract_GeneratesFilesWithoutANamespacePrefix() {
        // Arrange & Act
        var result = GeneratorHarness.Run(_source);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        result.GeneratedSources.Keys.Should().Contain("GlobalRepository.Authorization.g.cs").And.Contain("GlobalClient.HttpClient.g.cs").And.Contain("IGlobalRepository.Permissions.g.cs");
    }

    [Fact]
    public async Task GlobalNamespaceContract_EnforcesAuthorizationInProcess() {
        // Arrange
        await using var provider = TestHost.BuildServices(_assembly.Value, TestHost.Anonymous);
        await using var scope = provider.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService(_assembly.Value.GetType("IGlobalRepository", throwOnError: true)!);

        // Act
        var act = () => GeneratedCode.InvokeAsync(repository, "GetAsync", 1);

        // Assert
        await act.Should().ThrowExactlyAsync<UnauthorizedAccessException>();
    }
}