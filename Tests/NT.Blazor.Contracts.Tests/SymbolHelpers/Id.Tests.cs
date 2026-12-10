using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.ClientGeneration;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Reflection;
using Xunit;

namespace NT.Blazor.Contracts.Tests.SymbolHelpers;

/// <summary>
///     Parameters named like C# keywords: the generated client and endpoints still compile, and the value travels under the name the contract gave it.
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
            }

            [GenerateEndpoints]
            public class KeywordService : IKeywords
            {
                public Task<string> GetAsync(string @class, int @event, string @namespace) => Task.FromResult($"{@class}/{@event}/{@namespace}");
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
}