using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ClientGeneration;

/// <summary>
///     The request a generated client sends: a key per item of a collection, route values wherever the parameter is declared, and ValueTask methods that return what the endpoint answered.
/// </summary>
public class QueryCollectionsTests {
    private const string _source = """
        namespace Demo.Query
        {
            using System.Collections.Generic;
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IItems
            {
                [NTHttpGet("/items/{id}")] Task<int> FindAsync(string term, int id, List<int> ids, IEnumerable<string>? tags = null);
                [NTHttpGet("/count")] ValueTask<int> CountAsync();
                [NTHttpPost("/touch")] ValueTask TouchAsync();
            }

            [GenerateHttpClient]
            public partial class ItemClient : IItems { }
        }
        """;

    [Fact]
    public async Task CollectionsAndRouteValue_AreSentAsRepeatedKeysAndASegment() {
        // Arrange
        var (client, handler) = Create("1");

        // Act
        await GeneratedCode.InvokeAsync(client, "FindAsync", "a b", 7, new List<int> { 3, 1 }, new[] { "x", "y" });

        // Assert
        handler.Requests.Single().RequestUri!.PathAndQuery.Should().Be("/items/7?term=a%20b&ids=3&ids=1&tags=x&tags=y");
    }

    [Fact]
    public async Task NullCollection_IsLeftOutOfTheQueryString() {
        // Arrange
        var (client, handler) = Create("1");

        // Act
        await GeneratedCode.InvokeAsync(client, "FindAsync", "a", 7, new List<int>(), null);

        // Assert
        handler.Requests.Single().RequestUri!.PathAndQuery.Should().Be("/items/7?term=a");
    }

    [Fact]
    public async Task ValueTaskMethod_ReturnsTheContentTheEndpointAnswered() {
        // Arrange
        var (client, _) = Create("42");

        // Act
        var count = await (ValueTask<int>)client.GetType().GetMethod("CountAsync")!.Invoke(client, [])!;

        // Assert
        count.Should().Be(42);
    }

    [Fact]
    public async Task ValueTaskMethodWithoutAResult_CompletesAfterTheRequestWasSent() {
        // Arrange
        var (client, handler) = Create("null");

        // Act
        await (ValueTask)client.GetType().GetMethod("TouchAsync")!.Invoke(client, [])!;

        // Assert
        handler.Requests.Single().Method.Should().Be(HttpMethod.Post);
    }

    private static (object Client, RecordingHandler Handler) Create(string json) {
        var assembly = GeneratorHarness.CompileAndLoad(_source);
        var handler = new RecordingHandler(json);
        return (Activator.CreateInstance(assembly.GetType("Demo.Query.ItemClient", throwOnError: true)!, new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") })!, handler);
    }
}