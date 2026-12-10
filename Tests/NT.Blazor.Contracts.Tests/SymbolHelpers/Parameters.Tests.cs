using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using NT.Blazor.Contracts.Tests.ClientGeneration;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Reflection;
using Xunit;

namespace NT.Blazor.Contracts.Tests.SymbolHelpers;

/// <summary>
///     The parameter list of generated methods: params arrays keep their modifier, and by-reference parameters keep theirs on the methods that can't be sent.
/// </summary>
public class ParametersTests {
    private const string _source = """
        namespace Demo.Modifiers
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IModifiers
            {
                [NTHttpGet("/join")] Task<string> JoinAsync(params string[] values);
                [NTHttpGet("/by-reference")] Task<int> ByReferenceAsync(in int read, out int write, ref int both);
            }

            [GenerateEndpoints]
            public class ModifierService : IModifiers
            {
                public Task<string> JoinAsync(params string[] values) => Task.FromResult(string.Join("+", values));
                public Task<int> ByReferenceAsync(in int read, out int write, ref int both) { write = 0; return Task.FromResult(read + both); }
            }

            [GenerateHttpClient]
            public partial class ModifierClient : IModifiers { }
        }
        """;

    [Fact]
    public async Task ParamsParameter_IsStillAParamsParameterOnTheClientAndReachesTheEndpoint() {
        // Arrange
        var result = GeneratorHarness.Run(_source);
        var assembly = GeneratedCode.Load(result);
        await using var app = await TestHost.StartAsync(assembly);
        var client = Activator.CreateInstance(assembly.GetType("Demo.Modifiers.ModifierClient", throwOnError: true)!, TestHost.Client(app))!;

        // Act
        var joined = await GeneratedCode.InvokeAsync(client, "JoinAsync", new object[] { new[] { "a", "b" } });

        // Assert
        client.GetType().GetMethod("JoinAsync")!.GetParameters().Single().IsDefined(typeof(ParamArrayAttribute)).Should().BeTrue();
        joined.Should().Be("a+b");
    }

    [Fact]
    public void ByReferenceParameters_KeepTheirModifiersOnTheClientMethod() {
        // Arrange
        var result = GeneratorHarness.Run(_source);

        // Act
        var parameters = GeneratedCode.Load(result).GetType("Demo.Modifiers.ModifierClient", throwOnError: true)!.GetMethod("ByReferenceAsync")!.GetParameters();

        // Assert
        parameters.Select(p => (p.ParameterType.IsByRef, p.IsIn, p.IsOut)).Should().Equal([(true, true, false), (true, false, true), (true, false, false)]);
    }

    [Fact]
    public void ByReferenceParameters_ClientMethodThrowsNotSupportedAndNTBC0004IsReported() {
        // Arrange
        var result = GeneratorHarness.Run(_source);
        var client = Activator.CreateInstance(GeneratedCode.Load(result).GetType("Demo.Modifiers.ModifierClient", throwOnError: true)!, new HttpClient())!;
        var method = client.GetType().GetMethod("ByReferenceAsync")!;

        // Act
        var act = () => method.Invoke(client, [1, 0, 2]);

        // Assert
        act.Should().Throw<TargetInvocationException>().WithInnerException<NotSupportedException>().WithMessage("*ByReferenceAsync*NTBC0004*");
        result.GeneratorDiagnostics.Should().Contain(d => d.Id == "NTBC0004" && d.Severity == DiagnosticSeverity.Warning);
    }
}