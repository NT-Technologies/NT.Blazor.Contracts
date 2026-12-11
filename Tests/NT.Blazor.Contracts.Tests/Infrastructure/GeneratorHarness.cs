using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;
using Xunit;

namespace NT.Blazor.Contracts.Tests.Infrastructure;

internal sealed record GeneratorResult(
    Compilation Compilation,
    ImmutableArray<Diagnostic> GeneratorDiagnostics,
    IReadOnlyDictionary<string, string> GeneratedSources) {
    public string Source(string fileNameSuffix) =>
        GeneratedSources.Single(kv => kv.Key.EndsWith(fileNameSuffix, StringComparison.Ordinal)).Value;

    public IEnumerable<Diagnostic> CompilationErrors =>
        Compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
}

internal static class GeneratorHarness {
    private static readonly CSharpParseOptions _parseOptions = new(LanguageVersion.Latest);

    private static readonly Lazy<IReadOnlyList<MetadataReference>> _references = new(() =>
            [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Append(typeof(NTAuthorizeAttribute).Assembly.Location)
            .Append(typeof(global::NTResult.NTResult).Assembly.Location)
            .Append(typeof(global::NTResult.AspNetCore.Http.Ext.IResultExt).Assembly.Location)
            .Append(typeof(Asp.Versioning.ApiVersion).Assembly.Location)
            .Append(typeof(Asp.Versioning.ApiVersioningOptions).Assembly.Location)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))]);

    /// <summary>
    ///     Runs the generator, asserts everything compiles, then runs the analyzer over the result.
    /// </summary>
    public static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(DiagnosticAnalyzer analyzer, params string[] sources) {
        var result = Run(sources);
        result.CompilationErrors.Should().BeEmpty();

        var exceptions = new List<Exception>();
        var options = new CompilationWithAnalyzersOptions(new AnalyzerOptions([]), (ex, _, _) => exceptions.Add(ex), concurrentAnalysis: false, logAnalyzerExecutionTime: false);
        var diagnostics = await result.Compilation.WithAnalyzers([analyzer], options).GetAnalyzerDiagnosticsAsync();

        exceptions.Should().BeEmpty();
        return diagnostics;
    }

    /// <summary>
    ///     Runs the generator, asserts everything compiles, and loads the result.
    /// </summary>
    public static Assembly CompileAndLoad(params string[] sources) {
        var result = Run(sources);
        result.GeneratorDiagnostics.Should().BeEmpty();

        using var stream = new MemoryStream();
        var emit = result.Compilation.Emit(stream);
        emit.Success.Should().BeTrue(string.Join(Environment.NewLine,
            emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));

        return Assembly.Load(stream.ToArray());
    }

    /// <summary>
    ///     Compiles a library the way a referenced project is built: an assembly plus its XML documentation file.
    /// </summary>
    public static (MetadataReference Reference, AdditionalText Documentation) CompileLibrary(string source) {
        using var assembly = new MemoryStream();
        using var documentation = new MemoryStream();
        var emit = Compile([source], []).Emit(assembly, xmlDocumentationStream: documentation);
        emit.Success.Should().BeTrue(string.Join(Environment.NewLine, emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));

        documentation.Position = 0;
        var xml = new StreamReader(documentation).ReadToEnd();
        return (MetadataReference.CreateFromImage(assembly.ToArray()), new InMemoryAdditionalText("Shared.xml", xml));
    }

    public static object? InvokeStatic(Assembly assembly, string typeName, string methodName, params object[] args) =>
        assembly.GetType(typeName, throwOnError: true)!.GetMethod(methodName)!.Invoke(null, args);

    public static GeneratorResult Run(params string[] sources) => Run([], [], sources);

    /// <summary>
    ///     Runs the generator with extra references (e.g. a compiled Shared project) and additional files (e.g. its XML docs).
    /// </summary>
    public static GeneratorResult Run(IEnumerable<MetadataReference> references, IEnumerable<AdditionalText> additionalFiles, params string[] sources) =>
        Run(Compile(sources, references), additionalFiles);

    /// <summary>
    ///     Runs the generator without one framework assembly, e.g. Microsoft.AspNetCore.Components.Web for a client outside Blazor.
    /// </summary>
    public static GeneratorResult RunWithout(string assemblyName, params string[] sources) => Run(Compile(sources, [], assemblyName), []);

    /// <summary>
    ///     Runs the generator with one reference swapped for another of the same assembly name, e.g. another version of NT.Blazor.Contracts.Abstractions.
    /// </summary>
    public static GeneratorResult RunReplacing(MetadataReference replacement, string assemblyName, params string[] sources) => Run(Compile(sources, [replacement], assemblyName), []);

    /// <summary>
    ///     Runs the generator in a project with MSBuild properties the generator reads, e.g. NTContractsGenerateClients.
    /// </summary>
    public static GeneratorResult RunWithProperties(IReadOnlyDictionary<string, string> properties, IEnumerable<MetadataReference> references, params string[] sources) =>
        Run(Compile(sources, references), [], properties);

    /// <summary>
    ///     Compiles a contracts library and a client project (NTContractsGenerateClients) that references it, asserts the client generates cleanly, and loads both.
    /// </summary>
    public static Assembly CompileAndLoadClientProject(string library, params string[] sources) {
        using var libraryImage = new MemoryStream();
        var libraryEmit = Compile([library], []).Emit(libraryImage);
        libraryEmit.Success.Should().BeTrue(string.Join(Environment.NewLine, libraryEmit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));

        var result = RunWithProperties(new Dictionary<string, string> { ["NTContractsGenerateClients"] = "true" }, [MetadataReference.CreateFromImage(libraryImage.ToArray())], sources);
        result.GeneratorDiagnostics.Should().BeEmpty();

        using var clientImage = new MemoryStream();
        var clientEmit = result.Compilation.Emit(clientImage);
        clientEmit.Success.Should().BeTrue(string.Join(Environment.NewLine, clientEmit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));

        libraryImage.Position = 0;
        clientImage.Position = 0;
        return new ClientProjectLoadContext(libraryImage).LoadFromStream(clientImage);
    }

    private static GeneratorResult Run(CSharpCompilation compilation, IEnumerable<AdditionalText> additionalFiles, IReadOnlyDictionary<string, string>? properties = null) {

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new Generator.ContractsGenerator().AsSourceGenerator()],
            additionalTexts: additionalFiles,
            parseOptions: _parseOptions,
            optionsProvider: new BuildProperties(properties ?? new Dictionary<string, string>()));

        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);

        var generated = driver.GetRunResult().GeneratedTrees
            .ToDictionary(t => Path.GetFileName(t.FilePath), t => t.ToString());

        return new GeneratorResult(output, diagnostics, generated);
    }

    /// <summary>
    ///     Runs the generator, swaps one source for an edited version, and runs it again on the same driver, so the second run's steps show what the edit invalidated.
    /// </summary>
    public static GeneratorRunResult RunAfterEdit(string[] sources, int editedIndex, string editedSource) {
        var compilation = Compile(sources, []);
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new Generator.ContractsGenerator().AsSourceGenerator()], parseOptions: _parseOptions, driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));
        driver = driver.RunGenerators(compilation);

        var edited = compilation.ReplaceSyntaxTree(compilation.SyntaxTrees.ElementAt(editedIndex), CSharpSyntaxTree.ParseText(editedSource, _parseOptions));
        return driver.RunGenerators(edited).GetRunResult().Results.Single();
    }

    private static CSharpCompilation Compile(IEnumerable<string> sources, IEnumerable<MetadataReference> references, string? without = null) =>
        CSharpCompilation.Create(
            "ContractsTests_" + Guid.NewGuid().ToString("N"),
            sources.Select(s => CSharpSyntaxTree.ParseText(s, _parseOptions)),
            _references.Value.Where(r => !string.Equals(Path.GetFileNameWithoutExtension(r.Display), without, StringComparison.OrdinalIgnoreCase)).Concat(references),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    /// <summary>
    ///     MSBuild properties as the compiler passes CompilerVisibleProperty items to generators: build_property.Name.
    /// </summary>
    private sealed class BuildProperties(IReadOnlyDictionary<string, string> _properties) : AnalyzerConfigOptionsProvider {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new Options(_properties.ToDictionary(p => "build_property." + p.Key, p => p.Value));

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => new Options([]);

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => new Options([]);

        private sealed class Options(Dictionary<string, string> _values) : AnalyzerConfigOptions {
            public override bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? value) => _values.TryGetValue(key, out value);
        }
    }

    /// <summary>
    ///     Loads a client project beside the in-memory contracts library it references; everything else comes from the test's own context.
    /// </summary>
    private sealed class ClientProjectLoadContext : AssemblyLoadContext {
        private readonly Assembly _library;

        public ClientProjectLoadContext(Stream library) => _library = LoadFromStream(library);

        protected override Assembly? Load(AssemblyName assemblyName) => assemblyName.Name == _library.GetName().Name ? _library : null;
    }

    private sealed class InMemoryAdditionalText(string _path, string _text) : AdditionalText {
        public override string Path => _path;

        public override Microsoft.CodeAnalysis.Text.SourceText GetText(CancellationToken cancellationToken = default) =>
            Microsoft.CodeAnalysis.Text.SourceText.From(_text);
    }
}