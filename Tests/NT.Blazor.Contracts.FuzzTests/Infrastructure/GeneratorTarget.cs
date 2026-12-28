using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.Collections.Immutable;

namespace NT.Blazor.Contracts.FuzzTests.Infrastructure;

/// <summary>
///     Runs the generator over one source file with the input in it. The references are bound once, in a base compilation, because that's most of the time a run takes.
/// </summary>
internal static class GeneratorTarget {
    private static readonly CSharpParseOptions _parseOptions = new(LanguageVersion.Latest);

    private static readonly CSharpCompilation _base = CSharpCompilation.Create("Fuzzed", [CSharpSyntaxTree.ParseText("", _parseOptions)],
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path)),
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    /// <summary>
    ///     The generator's diagnostics. Throws what the generator threw, which the compiler would only report as CS8785, and when what it generated isn't valid C#.
    /// </summary>
    public static ImmutableArray<Diagnostic> Run(string source, params AdditionalText[] files) {
        var compilation = _base.ReplaceSyntaxTree(_base.SyntaxTrees[0], CSharpSyntaxTree.ParseText(source, _parseOptions));
        var result = CSharpGeneratorDriver.Create([new Generator.ContractsGenerator().AsSourceGenerator()], files, _parseOptions).RunGenerators(compilation).GetRunResult().Results.Single();
        if (result.Exception is { } exception) {
            throw new InvalidOperationException("The generator threw.", exception);
        }

        foreach (var generated in result.GeneratedSources) {
            if (generated.SyntaxTree.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error) {
                throw new InvalidOperationException($"{generated.HintName} isn't valid C#: {error}");
            }
        }

        return result.Diagnostics;
    }
}