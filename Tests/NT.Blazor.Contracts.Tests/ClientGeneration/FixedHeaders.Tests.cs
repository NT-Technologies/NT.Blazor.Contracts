using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ClientGeneration;

/// <summary>
///     [NTHeaders("Name: value")] on the contract and on a method: the generated client sends them with every request, and ignores entries that name no header.
/// </summary>
public class FixedHeadersTests {
    private const string _source = """
        namespace Demo.Headers
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            [NTHeaders("X-Api: 1", "X-Trace:  t:1 ")]
            public interface IFixed
            {
                [NTHttpGet("/plain")]
                Task<int> PlainAsync();

                [NTHttpGet("/method"), NTHeaders("X-Method: m", "Malformed", ": no-name")]
                Task<int> MethodAsync([NTHeader("X-Tenant")] string tenant);

                [NTHttpGet("/single"), NTHeaders("X-Single: s")]
                Task<int> SingleAsync();
            }

            [GenerateHttpClient]
            public partial class Fixed : IFixed { }
        }
        """;

    [Theory]
    [InlineData("PlainAsync", new[] { "X-Api=1", "X-Trace=t:1" })]                                              // the contract's, split at the first colon and trimmed
    [InlineData("SingleAsync", new[] { "X-Api=1", "X-Trace=t:1", "X-Single=s" })]                               // a method's come after the contract's
    public async Task NTHeaders_AreSentWithTheRequest(string method, string[] expected) {
        // Arrange
        var handler = new RecordingHandler("1");
        var client = Create(handler);

        // Act
        await GeneratedCode.InvokeAsync(client, method);

        // Assert
        Sent(handler).Should().Equal(expected);
    }

    [Fact]
    public async Task NTHeadersWithoutAColonOrAName_AreNotSent() {
        // Arrange
        var handler = new RecordingHandler("1");
        var client = Create(handler);

        // Act
        await GeneratedCode.InvokeAsync(client, "MethodAsync", "acme");

        // Assert: the contract's, the method's valid entry and the header parameter; "Malformed" and ": no-name" are dropped
        Sent(handler).Should().Equal("X-Api=1", "X-Trace=t:1", "X-Method=m", "X-Tenant=acme");
    }

    private static object Create(RecordingHandler handler) {
        var assembly = GeneratorHarness.CompileAndLoad(_source);
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") };
        return Activator.CreateInstance(assembly.GetType("Demo.Headers.Fixed", throwOnError: true)!, http)!;
    }

    private static IEnumerable<string> Sent(RecordingHandler handler) =>
        handler.Requests.Single().Headers.Select(h => $"{h.Key}={string.Join(",", h.Value)}");
}