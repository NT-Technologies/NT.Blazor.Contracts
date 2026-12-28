using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NT.Blazor.Contracts.Tests.Infrastructure;

namespace NT.Blazor.Contracts.PropertyTests.ContractsGenerator;

/// <summary>
///     Edits that change no meaning (comments and blank lines, anywhere) regenerate nothing.
/// </summary>
public class CachingPropertyTests {
    // Standing warnings on the contract, the client and the server: diagnostics hold source positions, which mustn't reach the cached models
    private const string _warnings = """
        namespace Demo.Warned
        {
            using System.IO;
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IUploads
            {
                [NTHttpPost("/uploads"), NTAuthorize] Task SaveAsync([NTFile(ContentType = nameof(type))] Stream file, string type);
                [NTHttpPost("/uploads/{id}"), NTAuthorize(Policy = "Admin"), System.ComponentModel.DisplayName("Save one")] Task SaveAsync(int id);
            }

            [GenerateHttpClient] public partial class Client : IUploads { }

            [GenerateEndpoints, NTAuthorize]
            public class Uploads : IUploads
            {
                public Task SaveAsync(Stream file, string type) => Task.CompletedTask;
                public Task SaveAsync(int id) => Task.CompletedTask;
            }
        }
        """;

    private static readonly string[] _sources = [TestSources.Shared, TestSources.Server, TestSources.Client, TestSources.Versions, _warnings];

    [Fact]
    public void CommentsAndBlankLinesAnywhere_KeepEveryModelCached() =>
        Gen.Select(Gen.Int[0, _sources.Length - 1], Gen.Select(Gen.Int[0, 100_000], Gen.OneOf("\n\n", " /* note */ ", " // note\n")).Array[1, 5]).Sample((file, edits) => {
            // Arrange
            var root = CSharpSyntaxTree.ParseText(_sources[file], new CSharpParseOptions(LanguageVersion.Latest)).GetRoot();
            var tokens = root.DescendantTokens().Select(t => t.ToFullString()).ToArray();
            foreach (var (at, trivia) in edits) {
                // After a token, so a doc comment stays on what it documents
                tokens[at % tokens.Length] += trivia;
            }

            // Act
            var result = GeneratorHarness.RunAfterEdit(_sources, file, string.Concat(tokens));

            // Assert
            string[] steps = ["ClientModels", "ServerModels", "Contracts"];
            steps.SelectMany(step => result.TrackedSteps[step]).SelectMany(run => run.Outputs).Select(output => output.Reason)
                .Should().NotBeEmpty().And.OnlyContain(reason => reason == IncrementalStepRunReason.Cached || reason == IncrementalStepRunReason.Unchanged);
        });
}