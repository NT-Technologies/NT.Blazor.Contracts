using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.ClientGeneration;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Reflection;
using Xunit;

namespace NT.Blazor.Contracts.Tests.Converters;

/// <summary>
///     Which registered converter the generated client passes each response through: by the response it takes (with or without content, as a value or as a task) and the result it returns.
/// </summary>
public class FindClientTests {
    private const string _valueConverters = """
        [assembly: NT.Blazor.Contracts.ContractConverters(typeof(Demo.ClientConverters.Converters))]
        [assembly: System.Reflection.AssemblyTitle("Client converters")]
        namespace Demo.ClientConverters
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public static class Converters
            {
                public static string? Seen;

                public static string Describe(IContractResponse<string> response) => "converted:" + response.Content;

                public static void Check(IContractResponse response) => Seen = ((int)response.StatusCode).ToString();

                // Not a converter: it needs a second argument
                public static string Needs(IContractResponse<int> response, int other) => "unused";
            }

            public interface IPeople
            {
                [NTHttpGet("/name")] Task<string> NameAsync();
                [NTHttpGet("/count")] Task<int> CountAsync();
                [NTHttpPost("/ping")] Task PingAsync();
            }

            [GenerateHttpClient]
            public partial class People : IPeople { }
        }
        """;

    private const string _taskConverters = """
        [assembly: NT.Blazor.Contracts.ContractConverters(typeof(Demo.TaskConverters.Converters))]
        namespace Demo.TaskConverters
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public static class Converters
            {
                public static string? Settled;

                public static async Task Settle(Task<IContractResponse> response)
                {
                    using var result = await response;
                    Settled = "settled:" + (int)result.StatusCode;
                }
            }

            public interface IPeople
            {
                [NTHttpPost("/ping")] Task PingAsync();
            }

            [GenerateHttpClient]
            public partial class People : IPeople { }
        }
        """;

    private const string _plainReturnConverters = """
        [assembly: NT.Blazor.Contracts.ContractConverters(typeof(Demo.PlainReturn.Converters))]
        namespace Demo.PlainReturn
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public static class Converters
            {
                // Each takes the task but returns a plain value, so it can't be the client method's task
                public static string Odd(Task<IContractResponse<string>> response) => "converted";

                public static string Bare(Task<IContractResponse> response) => "converted";
            }

            public interface IPeople
            {
                [NTHttpGet("/name")] Task<string> NameAsync();
                [NTHttpPost("/ping")] Task PingAsync();
            }

            [GenerateHttpClient]
            public partial class People : IPeople { }
        }
        """;

    [Fact]
    public async Task ConverterTakingATaskButReturningAValue_IsNotUsed() {
        // Arrange
        var (client, _) = Create(_plainReturnConverters, "Demo.PlainReturn", "ann");

        // Act
        var name = await GeneratedCode.InvokeAsync(client, "NameAsync");

        // Assert
        name.Should().Be("ann");
    }
    [Fact]
    public async Task ConverterTakingTheResponseOfAValue_ReturnsItsResultForTheMethod() {
        // Arrange
        var (client, _) = Create(_valueConverters, "Demo.ClientConverters", "ann");

        // Act
        var name = await GeneratedCode.InvokeAsync(client, "NameAsync");

        // Assert
        name.Should().Be("converted:ann");
    }

    [Fact]
    public async Task MethodNoConverterFits_ReturnsTheContent() {
        // Arrange
        var (client, _) = Create(_valueConverters, "Demo.ClientConverters", "7");

        // Act
        var count = await GeneratedCode.InvokeAsync(client, "CountAsync");

        // Assert: Describe takes the response of a string, and Needs can't be called with one argument
        count.Should().Be(7);
    }

    [Fact]
    public async Task VoidConverterForAMethodWithoutAResult_ReceivesTheResponse() {
        // Arrange
        var (client, assembly) = Create(_valueConverters, "Demo.ClientConverters", "null");

        // Act
        await GeneratedCode.InvokeAsync(client, "PingAsync");

        // Assert
        assembly.GetType("Demo.ClientConverters.Converters")!.GetField("Seen")!.GetValue(null).Should().Be("200");
    }

    [Fact]
    public async Task TaskConverterReturningATask_ReceivesTheResponseOfAMethodWithoutAResult() {
        // Arrange
        var (client, assembly) = Create(_taskConverters, "Demo.TaskConverters", "null");

        // Act
        await GeneratedCode.InvokeAsync(client, "PingAsync");

        // Assert
        assembly.GetType("Demo.TaskConverters.Converters")!.GetField("Settled")!.GetValue(null).Should().Be("settled:200");
    }

    private static (object Client, Assembly Assembly) Create(string source, string ns, string json) {
        var assembly = GeneratorHarness.CompileAndLoad(source);
        var http = new HttpClient(new RecordingHandler(json)) { BaseAddress = new Uri("https://example.test/") };
        return (Activator.CreateInstance(assembly.GetType($"{ns}.People", throwOnError: true)!, http)!, assembly);
    }
}