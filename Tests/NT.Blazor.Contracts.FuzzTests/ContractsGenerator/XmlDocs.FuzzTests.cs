using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using NT.Blazor.Contracts.FuzzTests.Infrastructure;
using System.Text;

namespace NT.Blazor.Contracts.FuzzTests.ContractsGenerator;

/// <summary>
///     A referenced project's XML documentation file. The generator writes its text into string literals and attributes; a file it can't read documents nothing.
/// </summary>
internal static class XmlDocsFuzzTests {
    // No doc comments of its own, so the generator looks the method up in the file
    private const string _source = """
        namespace Demo {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IThings { [NTHttpGet("/a/{id}")] Task<string> GetAsync(int id); }
            [GenerateEndpoints] public class Things : IThings { public Task<string> GetAsync(int id) => Task.FromResult(""); }
        }
        """;

    public static void DocumentationFile(ReadOnlySpan<byte> data) => GeneratorTarget.Run(_source, new Documentation(Encoding.UTF8.GetString(data)));

    private sealed class Documentation(string _text) : AdditionalText {
        public override string Path => "Shared.xml";

        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(_text);
    }
}