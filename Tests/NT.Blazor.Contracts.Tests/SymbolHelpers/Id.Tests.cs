using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.ClientGeneration;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Reflection;
using Xunit;

namespace NT.Blazor.Contracts.Tests.SymbolHelpers;

/// <summary>
///     Methods and parameters named like C# keywords, or like names the generated code uses: the generated client and endpoints still compile, and the value travels under the name the contract gave it.
/// </summary>
public class IdTests {
    private static readonly Lazy<Assembly> _assembly = new(() => GeneratorHarness.CompileAndLoad("""
        namespace Demo.Keywords
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IKeywords
            {
                [NTHttpGet("/keywords/{class}")]
                Task<string> GetAsync(string @class, int @event, [NTHeader("X-Namespace")] string @namespace);

                [NTHttpPost("/keywords/{_client}")]
                Task<string> @new(int _client, string _api, string _inner, string _authorizer, string @await);
            }

            [GenerateEndpoints]
            public class KeywordService : IKeywords
            {
                public Task<string> GetAsync(string @class, int @event, string @namespace) => Task.FromResult($"{@class}/{@event}/{@namespace}");

                public Task<string> @new(int _client, string _api, string _inner, string _authorizer, string @await) => Task.FromResult($"{_client}/{_api}/{_inner}/{_authorizer}/{@await}");
            }

            [GenerateHttpClient]
            public partial class KeywordClient : IKeywords { }
        }
        """));

    [Fact]
    public async Task KeywordParameterNames_ReachTheEndpointFromTheGeneratedClient() {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);
        var client = Activator.CreateInstance(_assembly.Value.GetType("Demo.Keywords.KeywordClient", throwOnError: true)!, TestHost.Client(app))!;

        // Act
        var echoed = await GeneratedCode.InvokeAsync(client, "GetAsync", "a", 2, "c");

        // Assert
        echoed.Should().Be("a/2/c");
    }

    [Fact]
    public async Task NamesTheGeneratedCodeUsesItself_ReachTheEndpointFromTheGeneratedClient() {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);
        var client = Activator.CreateInstance(_assembly.Value.GetType("Demo.Keywords.KeywordClient", throwOnError: true)!, TestHost.Client(app))!;

        // Act
        var echoed = await GeneratedCode.InvokeAsync(client, "new", 1, "b", "c", "d", "e");

        // Assert
        echoed.Should().Be("1/b/c/d/e");
    }
}