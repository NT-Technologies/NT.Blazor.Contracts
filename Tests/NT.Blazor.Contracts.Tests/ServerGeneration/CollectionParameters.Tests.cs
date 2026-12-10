using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ServerGeneration;

/// <summary>
///     Query parameters of collection types that are not arrays: the endpoint binds repeated keys and hands the implementation the collection type the contract declares.
/// </summary>
public class CollectionParametersTests {
    private const string _source = """
        namespace Demo.Collections
        {
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IBag
            {
                [NTHttpGet("/bag/list")] Task<string> ListAsync(List<int> values);
                [NTHttpGet("/bag/set")] Task<string> SetAsync(HashSet<string> values);
                [NTHttpGet("/bag/iset")] Task<string> ISetAsync(ISet<string> values);
                [NTHttpGet("/bag/sequence")] Task<string> SequenceAsync(IEnumerable<int> values);
                [NTHttpGet("/bag/optional-list")] Task<string> OptionalListAsync(List<int>? values = null);
                [NTHttpGet("/bag/optional-sequence")] Task<string> OptionalSequenceAsync(IEnumerable<int>? values = null);
            }

            [GenerateEndpoints]
            public class Bag : IBag
            {
                public Task<string> ListAsync(List<int> values) => Describe(values);
                public Task<string> SetAsync(HashSet<string> values) => Describe(values);
                public Task<string> ISetAsync(ISet<string> values) => Describe(values);
                public Task<string> SequenceAsync(IEnumerable<int> values) => Describe(values);
                public Task<string> OptionalListAsync(List<int>? values = null) => Describe(values);
                public Task<string> OptionalSequenceAsync(IEnumerable<int>? values = null) => Describe(values);

                private static Task<string> Describe<T>(IEnumerable<T>? values) => Task.FromResult(values is null ? "null"
                    : (values is T[] ? "array" : values.GetType().Name.Split('`')[0]) + ":" + string.Join(",", values));
            }
        }
        """;

    [Theory]
    [InlineData("/bag/list?values=3&values=1", "List:3,1")]
    [InlineData("/bag/set?values=a&values=b&values=a", "HashSet:a,b")]  // repeated values collapse, as in a set
    [InlineData("/bag/iset?values=a&values=b&values=a", "HashSet:a,b")]
    [InlineData("/bag/sequence?values=1&values=2", "array:1,2")]
    [InlineData("/bag/optional-list?values=7&values=8", "List:7,8")]
    [InlineData("/bag/optional-sequence?values=5", "array:5")]
    public async Task RepeatedQueryKeys_ReachTheImplementationAsTheDeclaredCollection(string url, string expected) {
        // Arrange
        await using var app = await TestHost.StartAsync(GeneratorHarness.CompileAndLoad(_source));

        // Act
        var described = await TestHost.Client(app).GetStringAsync(url, TestContext.Current.CancellationToken);

        // Assert
        described.Should().Be(expected);
    }

    [Theory]
    [InlineData("/bag/optional-list", "List:")]
    [InlineData("/bag/optional-sequence", "array:")]
    public async Task NullableCollectionWithoutQueryKeys_ReachesTheImplementationEmpty(string url, string expected) {
        // Arrange
        await using var app = await TestHost.StartAsync(GeneratorHarness.CompileAndLoad(_source));

        // Act
        var described = await TestHost.Client(app).GetStringAsync(url, TestContext.Current.CancellationToken);

        // Assert
        described.Should().Be(expected);
    }
}