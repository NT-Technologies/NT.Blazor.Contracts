using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.ClientGeneration;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Reflection;
using Xunit;

namespace NT.Blazor.Contracts.Tests.SymbolHelpers;

/// <summary>
///     A query object with a public static BindAsync(HttpContext) binds itself from the request, key/value pairs and collections included; a type whose BindAsync takes something else is bound property by property.
/// </summary>
public class HasBindAsyncTests {
    private static readonly Lazy<Assembly> _assembly = new(() => GeneratorHarness.CompileAndLoad("""
        namespace Demo.Binding
        {
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Http;
            using NT.Blazor.Contracts;

            // Reads its own properties from the query string, as "key,value" for each pair
            public class Paging
            {
                public int Number { get; set; }
                public KeyValuePair<string, int> Sort { get; set; }
                public List<KeyValuePair<string, bool>> Filters { get; set; } = [];
                public List<string> Tags { get; set; } = [];

                public static ValueTask<Paging?> BindAsync(HttpContext context)
                {
                    var query = context.Request.Query;
                    var sort = query[nameof(Sort)].Single()!.Split(',');
                    return ValueTask.FromResult<Paging?>(new Paging
                    {
                        Number = int.Parse(query[nameof(Number)].Single()!),
                        Sort = new(sort[0], int.Parse(sort[1])),
                        Filters = [.. query[nameof(Filters)].Select(f => f!.Split(',')).Select(p => new KeyValuePair<string, bool>(p[0], bool.Parse(p[1])))],
                        Tags = [.. query[nameof(Tags)].Select(t => t!)],
                    });
                }
            }

            // A BindAsync that does not take the request: minimal APIs ignore it
            public class Lookup
            {
                public int Id { get; set; }
                public string? Name { get; set; }

                public static ValueTask<Lookup?> BindAsync(string text) => throw new System.NotSupportedException();
            }

            public interface IBinding
            {
                [NTHttpGet("/paging")] Task<string> PageAsync(Paging paging);
                [NTHttpGet("/lookup")] Task<string> LookupAsync(Lookup lookup);
            }

            [GenerateEndpoints]
            public class BindingService : IBinding
            {
                public Task<string> PageAsync(Paging paging) =>
                    Task.FromResult($"{paging.Number}|{paging.Sort.Key}={paging.Sort.Value}|{string.Join(",", paging.Filters.Select(f => f.Key + "=" + f.Value))}|{string.Join(",", paging.Tags)}");

                public Task<string> LookupAsync(Lookup lookup) => Task.FromResult($"{lookup.Id}:{lookup.Name}");
            }

            [GenerateHttpClient]
            public partial class BindingClient : IBinding { }
        }
        """));

    [Fact]
    public async Task QueryObjectWithBindAsync_IsSentAndBoundAsKeyValuePairsAndCollections() {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);
        var client = Activator.CreateInstance(_assembly.Value.GetType("Demo.Binding.BindingClient", throwOnError: true)!, TestHost.Client(app))!;
        var paging = Activator.CreateInstance(_assembly.Value.GetType("Demo.Binding.Paging", throwOnError: true)!)!;
        Set(paging, "Number", 2);
        Set(paging, "Sort", Pair<string, int>("name", 1));
        Set(paging, "Filters", new List<KeyValuePair<string, bool>> { new("a", true), new("b", false) });
        Set(paging, "Tags", new List<string> { "x", "y" });

        // Act
        var echoed = await GeneratedCode.InvokeAsync(client, "PageAsync", paging);

        // Assert
        echoed.Should().Be("2|name=1|a=True,b=False|x,y");
    }

    [Fact]
    public async Task QueryObjectWhoseBindAsyncTakesNoRequest_IsBoundPropertyByProperty() {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);
        var client = Activator.CreateInstance(_assembly.Value.GetType("Demo.Binding.BindingClient", throwOnError: true)!, TestHost.Client(app))!;
        var lookup = Activator.CreateInstance(_assembly.Value.GetType("Demo.Binding.Lookup", throwOnError: true)!)!;
        Set(lookup, "Id", 5);
        Set(lookup, "Name", "five");

        // Act
        var echoed = await GeneratedCode.InvokeAsync(client, "LookupAsync", lookup);

        // Assert
        echoed.Should().Be("5:five");
    }

    private static void Set(object target, string property, object? value) => target.GetType().GetProperty(property)!.SetValue(target, value);

    private static KeyValuePair<TKey, TValue> Pair<TKey, TValue>(TKey key, TValue value) => new(key, value);
}