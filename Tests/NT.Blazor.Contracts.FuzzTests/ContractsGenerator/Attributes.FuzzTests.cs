using Asp.Versioning;
using Microsoft.CodeAnalysis.CSharp;
using NT.Blazor.Contracts.FuzzTests.Infrastructure;
using System.Text;

namespace NT.Blazor.Contracts.FuzzTests.ContractsGenerator;

/// <summary>
///     The text in a contract's attributes, which only the generator checks: whatever it says, the generator reports a diagnostic or writes valid C#.
/// </summary>
internal static class AttributesFuzzTests {

    public static void RouteTemplate(ReadOnlySpan<byte> data) => GeneratorTarget.Run(Contract("", $"[NTHttpGet({Literal(data)})]"));

    /// <summary>Also checks that NTBC0019 is reported exactly when Asp.Versioning rejects the version.</summary>
    public static void ApiVersion(ReadOnlySpan<byte> data) {
        var version = Encoding.UTF8.GetString(data);

        var reported = GeneratorTarget.Run(Contract($"[NTApiVersion({Literal(data)})]", "[NTHttpGet(\"/a/{id}\")]")).Any(d => d.Id == "NTBC0019");

        // .NET's number parsing ignores null characters after the digits, so Asp.Versioning accepts them there; reporting one is right
        if (!version.Contains('\0') && reported == ApiVersionParser.Default.TryParse(version, out _)) {
            throw new InvalidOperationException($"NTBC0019 {(reported ? "reported for a version Asp.Versioning accepts" : "not reported for a version Asp.Versioning rejects")}: '{version}'.");
        }
    }

    public static void FixedHeader(ReadOnlySpan<byte> data) => GeneratorTarget.Run(Contract($"[NTHeaders({Literal(data)}, \"X-Fixed: 1\")]", "[NTHttpPost(\"/a/{id}\")]"));

    // A literal, so the input reaches the generator rather than failing in the C# compiler
    private static string Literal(ReadOnlySpan<byte> data) => SymbolDisplay.FormatLiteral(Encoding.UTF8.GetString(data), quote: true);

    private static string Contract(string contractAttribute, string methodAttribute) => $$"""
        namespace Demo {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            {{contractAttribute}} public interface IThings { {{methodAttribute}} Task<string> GetAsync(int id, string? name = null, string[]? tags = null); }
            [GenerateEndpoints] public class Things : IThings { public Task<string> GetAsync(int id, string? name = null, string[]? tags = null) => Task.FromResult(""); }
            [GenerateHttpClient] public partial class ThingsClient : IThings { }
        }
        """;
}