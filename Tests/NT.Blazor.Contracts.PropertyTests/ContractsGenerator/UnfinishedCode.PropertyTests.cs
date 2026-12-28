using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using NT.Blazor.Contracts.Generator;
using NT.Blazor.Contracts.Tests.Infrastructure;

namespace NT.Blazor.Contracts.PropertyTests.ContractsGenerator;

/// <summary>
///     The generator and analyzers run on every keystroke, over code that doesn't compile yet. They must not throw on it: a generator that throws takes every generated type away until the next edit.
/// </summary>
public class UnfinishedCodePropertyTests {
    private const string _page = """
        namespace Demo.Pages
        {
            using System.Net.Http;
            using System.Threading.Tasks;
            using Demo.Shared;
            using Microsoft.AspNetCore.Components;
            using NT.Blazor.Contracts;

            public interface IDownloads { [NTHttpGet("/download")] Task<HttpResponseMessage> DownloadAsync(); }

            public class Page : ComponentBase
            {
                [Inject] public IMyRepository Repository { get; set; } = default!;
                [Inject] public IContractAuthorizer<IMyRepository> Permissions { get; set; } = default!;
                [Inject] public IDownloads Downloads { get; set; } = default!;
                private bool _canSave;

                protected override async Task OnInitializedAsync()
                {
                    _canSave = await Permissions.CanSaveAsync();
                    if (_canSave) { await Repository.SaveAsync(new MyDto(1, "a")); }
                    using var response = await Downloads.DownloadAsync();
                    var other = await Downloads.DownloadAsync();
                    foreach (var item in new[] { Downloads.DownloadAsync() }) { (await item).Dispose(); }
                    await Repository.SaveAsync(new MyDto(2, "b"));
                }
            }
        }
        """;

    private static readonly string[] _sources = [TestSources.Shared, TestSources.Server, TestSources.Client, TestSources.Versions, _page];

    private static readonly SyntaxToken[][] _tokens = [.. _sources.Select(source => CSharpSyntaxTree.ParseText(source).GetRoot().DescendantTokens().ToArray())];

    // Which file, and one to three edits of it: where, how many tokens go, and which token (if any) comes from elsewhere in the file instead
    private static readonly Gen<(int File, (int At, int Remove, int Insert)[] Edits)> _edits = Gen.Select(Gen.Int[0, _sources.Length - 1], Gen.Select(Gen.Int[0, 100_000], Gen.Int[0, 4], Gen.Int[-100_000, 100_000]).Array[1, 3]);

    [Fact]
    public async Task CodeWithTokensMissingOrMisplaced_NeverMakesTheGeneratorOrAnalyzersThrow() =>
        await _edits.SampleAsync(async edit => {
            // Arrange
            string[] sources = [.. _sources];
            sources[edit.File] = Apply(edit.File, edit.Edits);

            // Act
            var result = GeneratorHarness.Run(sources);
            var thrown = new List<Exception>();
            var options = new CompilationWithAnalyzersOptions(new AnalyzerOptions([]), (exception, _, _) => thrown.Add(exception), concurrentAnalysis: false, logAnalyzerExecutionTime: false);
            await result.Compilation.WithAnalyzers([new UnguardedCallAnalyzer(), new UndisposedResponseAnalyzer()], options).GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);

            // Assert: CS8785 is how the compiler reports a generator that threw
            result.GeneratorDiagnostics.Where(d => d.Id == "CS8785").Select(d => d.Descriptor.Description.ToString()).Should().BeEmpty();
            thrown.Should().BeEmpty();
        }, print: edit => Apply(edit.File, edit.Edits));

    private static string Apply(int file, (int At, int Remove, int Insert)[] edits) {
        var tokens = _tokens[file].Select(t => t.ToFullString()).ToList();
        foreach (var (at, remove, insert) in edits) {
            var start = at % tokens.Count;
            tokens.RemoveRange(start, Math.Min(remove, tokens.Count - start - 1));
            if (insert >= 0) {
                tokens.Insert(start, _tokens[file][insert % _tokens[file].Length].ToFullString());
            }
        }

        return string.Concat(tokens);
    }
}