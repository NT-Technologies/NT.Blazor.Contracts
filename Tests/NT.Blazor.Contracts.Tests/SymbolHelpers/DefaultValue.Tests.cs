using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.ClientGeneration;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Reflection;
using Xunit;

namespace NT.Blazor.Contracts.Tests.SymbolHelpers;

/// <summary>
///     Default values on contract parameters: the generated client class keeps them, so a caller can leave the argument out as through the interface.
/// </summary>
public class DefaultValueTests {
    private static readonly Lazy<Assembly> _assembly = new(() => GeneratorHarness.CompileAndLoad("""
        namespace Demo.Defaults
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public enum Mode { Fast, Slow }

            public interface IDefaults
            {
                [NTHttpGet("/defaults")]
                Task<string> GetAsync(bool on = true, bool off = false, double nan = double.NaN, double high = double.PositiveInfinity, double low = double.NegativeInfinity,
                    float fnan = float.NaN, float fhigh = float.PositiveInfinity, float flow = float.NegativeInfinity, double number = 1.5, int count = 4, Mode mode = Mode.Slow, string text = "a\"b", string? none = null);
            }

            [GenerateEndpoints]
            public class DefaultService : IDefaults
            {
                public Task<string> GetAsync(bool on = true, bool off = false, double nan = double.NaN, double high = double.PositiveInfinity, double low = double.NegativeInfinity,
                    float fnan = float.NaN, float fhigh = float.PositiveInfinity, float flow = float.NegativeInfinity, double number = 1.5, int count = 4, Mode mode = Mode.Slow, string text = "a\"b", string? none = null) =>
                    Task.FromResult(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{on}|{off}|{nan}|{high}|{low}|{fnan}|{fhigh}|{flow}|{number}|{count}|{mode}|{text}|{none ?? "null"}"));
            }

            [GenerateHttpClient]
            public partial class DefaultClient : IDefaults { }
        }
        """));

    [Fact]
    public async Task ClientCalledWithoutArguments_SendsTheDefaultsTheContractDeclares() {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);
        var client = Activator.CreateInstance(_assembly.Value.GetType("Demo.Defaults.DefaultClient", throwOnError: true)!, TestHost.Client(app))!;
        var method = client.GetType().GetMethod("GetAsync")!;

        // Act
        var echoed = await GeneratedCode.InvokeAsync(client, "GetAsync", method.GetParameters().Select(p => p.DefaultValue).ToArray());

        // Assert
        echoed.Should().Be("True|False|NaN|Infinity|-Infinity|NaN|Infinity|-Infinity|1.5|4|Slow|a\"b|null");
    }
}