using AwesomeAssertions;
using Xunit;

namespace NT.Blazor.Contracts.Tests.UndisposedResponseAnalyzer;

/// <summary>
///     NTBC0017: a method that passes on what a contract call returns is a source itself; one that doesn't, isn't, however often it's called.
/// </summary>
public class WrapperMethodsTests {
    [Fact]
    public async Task WrapperCalledTwice_ReportsEachCall() {
        // Arrange & Act
        var diagnostics = await ResponsePage.AnalyzeAsync("await Fetch(downloads); await Fetch(downloads);");

        // Assert
        diagnostics.Should().HaveCount(2).And.OnlyContain(d => d.GetMessage().Contains("'Page.Fetch'"));
        diagnostics.Select(d => d.Location.GetLineSpan().StartLinePosition.Character).Distinct().Should().HaveCount(2);
    }

    [Fact]
    public async Task MethodCreatingItsOwnResponse_ReportsNothingHoweverOftenItIsCalled() {
        // Arrange
        const string Members = "private static Task<HttpResponseMessage> Create() => Task.FromResult(new HttpResponseMessage());";

        // Act
        var diagnostics = await ResponsePage.AnalyzeAsync("await Create(); await Create();", Members);

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Fact]
    public async Task RecursiveWrapper_ReportsItsCaller() {
        // Arrange
        const string Members = "private static Task<HttpResponseMessage> Retry(IDownloads downloads, int times) => times == 0 ? downloads.DownloadAsync() : Retry(downloads, times - 1);";

        // Act
        var diagnostics = await ResponsePage.AnalyzeAsync("await Retry(downloads, 2);", Members);

        // Assert
        diagnostics.Should().ContainSingle().Which.GetMessage().Should().Contain("'Page.Retry'");
    }

    [Fact]
    public async Task RecursiveMethodWithoutAContractCall_ReportsNothing() {
        // Arrange
        const string Members = "private static Task<HttpResponseMessage> Never(int times) => Never(times + 1);";

        // Act
        var diagnostics = await ResponsePage.AnalyzeAsync("await Never(0);", Members);

        // Assert
        diagnostics.Should().BeEmpty();
    }
}