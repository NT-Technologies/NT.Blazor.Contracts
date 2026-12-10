using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using NT.Blazor.Contracts.Tests.ClientGeneration;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ContractRequest;

/// <summary>
///     Collections the query string can't carry: any type enumerating items that isn't an array or one of the collection types the server converts to, which a method can't send.
/// </summary>
public class NonArrayCollectionTests {

    [Theory]
    [InlineData("Dictionary<string, int> map")]
    [InlineData("Bag bag")]                       // implements IEnumerable<int>, but is not one of the supported collection types
    [InlineData("Queue<int> queue")]
    public void CollectionTypeTheQueryStringCannotCarry_ReportsNTBC0004(string parameter) {
        // Arrange
        var source = Source(parameter);

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        var diagnostic = result.GeneratorDiagnostics.Should().ContainSingle(d => d.Id == "NTBC0004").Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Warning);
        diagnostic.GetMessage().Should().Contain("IUnderTest.FindAsync").And.Contain("collection parameter").And.Contain("must hold simple values");
        result.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public async Task TypeThatIsNotACollection_IsSentAsAQueryObject() {
        // Arrange
        var assembly = GeneratorHarness.CompileAndLoad(Source("Filter filter"));
        var handler = new RecordingHandler("1");
        var client = Activator.CreateInstance(assembly.GetType("Demo.Collections.Svc", throwOnError: true)!, new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") })!;
        var filter = Activator.CreateInstance(assembly.GetType("Demo.Collections.Filter", throwOnError: true)!)!;
        filter.GetType().GetProperty("Text")!.SetValue(filter, "abc");

        // Act
        await GeneratedCode.InvokeAsync(client, "FindAsync", filter);

        // Assert
        handler.Requests.Single().RequestUri!.PathAndQuery.Should().Be("/find?Text=abc");
    }

    private static string Source(string parameter) => $$"""
        namespace Demo.Collections
        {
            using System.Collections;
            using System.Collections.Generic;
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public class Bag : IEnumerable<int>
            {
                public IEnumerator<int> GetEnumerator() => throw new System.NotSupportedException();
                IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            }

            public class Filter { public string? Text { get; set; } }

            public interface IUnderTest
            {
                [NTHttpGet("/find")] Task<int> FindAsync({{parameter}});
            }

            [GenerateHttpClient]
            public partial class Svc : IUnderTest { }
        }
        """;
}