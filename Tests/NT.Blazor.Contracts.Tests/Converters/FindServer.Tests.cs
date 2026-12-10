using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Reflection;
using Xunit;

namespace NT.Blazor.Contracts.Tests.Converters;

/// <summary>
///     Which registered converter turns a contract method's result into the endpoint's response: converters are matched by signature, so generic ones unify with the result type.
/// </summary>
public class FindServerTests {
    private const string _converters = """
        [assembly: NT.Blazor.Contracts.ContractConverters(typeof(Demo.ServerConverters.Converters))]
        [assembly: System.Reflection.AssemblyTitle("Server converters")]
        namespace Demo.ServerConverters
        {
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Http;

            public static class Converters
            {
                public static IResult Items<T>(T[] items) => Results.Text("items:" + string.Join(",", items));
                public static IResult Same<T>(Dictionary<T, T> map) => Results.Text("same:" + map.Count);
                public static async Task<IResult> Done(Task task) { await task; return Results.Text("done"); }
                public static async Task<IResult> Whole<T>(Task<List<T>> task) => Results.Text("whole:" + (await task).Count);
            }
        }
        """;

    private static readonly Lazy<Assembly> _assembly = new(() => GeneratorHarness.CompileAndLoad(_converters, Contract("""
        [NTHttpGet("/array")] Task<int[]> ArrayAsync();
        [NTHttpGet("/matrix")] Task<int[][]> MatrixAsync();
        [NTHttpGet("/same")] Task<Dictionary<string, string>> SameAsync();
        [NTHttpGet("/mixed")] Task<Dictionary<string, int>> MixedAsync();
        [NTHttpGet("/done")] Task DoneAsync();
        [NTHttpGet("/whole")] Task<List<string>> WholeAsync();
        """, """
        public Task<int[]> ArrayAsync() => Task.FromResult(new[] { 1, 2, 3 });
        public Task<int[][]> MatrixAsync() => Task.FromResult(new[] { new[] { 1 } });
        public Task<Dictionary<string, string>> SameAsync() => Task.FromResult(new Dictionary<string, string> { ["a"] = "x", ["b"] = "y" });
        public Task<Dictionary<string, int>> MixedAsync() => Task.FromResult(new Dictionary<string, int> { ["a"] = 1 });
        public Task DoneAsync() => Task.CompletedTask;
        public Task<List<string>> WholeAsync() => Task.FromResult(new List<string> { "p", "q" });
        """)));

    [Theory]
    [InlineData("/array", "items:1,2,3")]        // T[] unifies with int[]
    [InlineData("/matrix", "items:System.Int32[]")] // and with int[][], where T is int[]
    [InlineData("/same", "same:2")]              // Dictionary<T, T> unifies when both arguments are the same type
    [InlineData("/done", "done")]                // a converter that takes the Task of a method without a result
    [InlineData("/whole", "whole:2")]            // a generic converter that takes the Task of the result
    public async Task MatchingConverter_BuildsTheResponse(string url, string expected) {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);

        // Act
        var body = await TestHost.Client(app).GetStringAsync(url, TestContext.Current.CancellationToken);

        // Assert
        body.Should().Be(expected);
    }

    [Fact]
    public async Task ResultNoConverterFits_IsSentAsJson() {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);

        // Act
        var body = await TestHost.Client(app).GetStringAsync("/mixed", TestContext.Current.CancellationToken);

        // Assert: Dictionary<T, T> does not unify with Dictionary<string, int>
        body.Should().Be("{\"a\":1}");
    }

    [Fact]
    public void TwoConvertersOfTheSameShape_ReportNTBC0011NamingTheMethod() {
        // Arrange
        var source = _converters.Replace("public static class Converters", "public static class Twin { public static IResult Items<T>(T[] items) => Results.Empty; }\n            public static class Converters")
            .Replace("typeof(Demo.ServerConverters.Converters)", "typeof(Demo.ServerConverters.Converters), typeof(Demo.ServerConverters.Twin)");

        // Act
        var result = GeneratorHarness.Run(source, Contract("[NTHttpGet(\"/array\")] Task<int[]> ArrayAsync();", "public Task<int[]> ArrayAsync() => Task.FromResult(new[] { 1 });"));

        // Assert
        var diagnostic = result.GeneratorDiagnostics.Should().ContainSingle(d => d.Id == "NTBC0011").Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("IConverted.ArrayAsync").And.Contain("Items");
    }

    private static string Contract(string members, string implementation) => $$"""
        namespace Demo.ServerConverters
        {
            using System.Collections.Generic;
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IConverted
            {
                {{members}}
            }

            [GenerateEndpoints]
            public class Converted : IConverted
            {
                {{implementation}}
            }
        }
        """;
}