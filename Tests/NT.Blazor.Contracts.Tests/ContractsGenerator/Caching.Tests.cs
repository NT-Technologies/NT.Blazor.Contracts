using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ContractsGenerator;

/// <summary>
///     The incremental pipeline: edits that don't change a model's meaning must not regenerate its output.
/// </summary>
public class CachingTests {

    // A client whose file has no FileName: warning NTBC0014 stands on the class while it's edited
    private const string _clientWithWarning = """
        namespace Demo.Warned
        {
            using System.IO;
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IUploads
            {
                [NTHttpPost("/uploads")] Task UploadAsync([NTFile(ContentType = nameof(type))] Stream file, string type);
            }

            [GenerateHttpClient]
            public partial class Uploads : IUploads { }
        }
        """;

    public static TheoryData<string, string[], string> ModelsWithAStandingWarning => new() {
        { "ServerModels", [TestSources.Shared, TestSources.Server.Replace("[GenerateEndpoints]", "[GenerateEndpoints, Microsoft.AspNetCore.Authorization.Authorize]")], "NTBC0008" },
        { "ClientModels", [_clientWithWarning], "NTBC0014" },
    };

    [Theory]
    [MemberData(nameof(ModelsWithAStandingWarning))]
    public void ClassWithAWarningAndShiftedPositions_KeepsTheModelCached(string step, string[] sources, string _) {
        // Arrange: blank lines shift the warning's position without changing the class's meaning
        var edited = "\r\n\r\n" + sources[^1];

        // Act
        var result = GeneratorHarness.RunAfterEdit(sources, sources.Length - 1, edited);

        // Assert
        var reasons = result.TrackedSteps[step].SelectMany(run => run.Outputs).Select(output => output.Reason).ToList();
        reasons.Should().NotBeEmpty();
        reasons.Should().OnlyContain(reason => reason == IncrementalStepRunReason.Cached || reason == IncrementalStepRunReason.Unchanged);
    }

    [Theory]
    [MemberData(nameof(ModelsWithAStandingWarning))]
    public void ClassWithAWarningAndShiftedPositions_ReportsTheWarningWhereItMoved(string _, string[] sources, string id) {
        // Arrange
        var line = GeneratorHarness.Run(sources).GeneratorDiagnostics.Single(d => d.Id == id).Location.GetLineSpan().StartLinePosition.Line;

        // Act
        var result = GeneratorHarness.RunAfterEdit(sources, sources.Length - 1, "\r\n\r\n" + sources[^1]);

        // Assert
        result.Diagnostics.Single(d => d.Id == id).Location.GetLineSpan().StartLinePosition.Line.Should().Be(line + 2);
    }

    [Fact]
    public void OneContractEdited_RegeneratesOnlyItsPermissions() {
        // Arrange: two contracts; a policy added to one of them
        string[] sources = [TestSources.Shared, TestSources.Server, TestSources.Versions];
        var edited = TestSources.Shared.Replace("[NTHttpGet(\"/api/my\")]", "[NTHttpGet(\"/api/my\"), NTAuthorize(Policy = \"Edited\")]");

        // Act
        var result = GeneratorHarness.RunAfterEdit(sources, 0, edited);

        // Assert
        var reasons = result.TrackedSteps["Contracts"].SelectMany(run => run.Outputs).Select(output => output.Reason).ToList();
        reasons.Should().ContainSingle(reason => reason == IncrementalStepRunReason.Modified);
        reasons.Should().OnlyContain(reason => reason == IncrementalStepRunReason.Modified || reason == IncrementalStepRunReason.Unchanged || reason == IncrementalStepRunReason.Cached);
    }

    [Fact]
    public void ServerSourcePositionsShifted_KeepsTheModelCached() {
        // Arrange: blank lines shift every source position in the server file without changing its meaning
        string[] sources = [TestSources.Shared, TestSources.Server];

        // Act
        var result = GeneratorHarness.RunAfterEdit(sources, 1, "\r\n\r\n" + TestSources.Server);

        // Assert: the model is equal to the previous one, so nothing downstream of it emits again
        var reasons = result.TrackedSteps["ServerModels"].SelectMany(run => run.Outputs).Select(output => output.Reason).ToList();
        reasons.Should().NotBeEmpty();
        reasons.Should().OnlyContain(reason => reason == IncrementalStepRunReason.Cached || reason == IncrementalStepRunReason.Unchanged);
    }
}