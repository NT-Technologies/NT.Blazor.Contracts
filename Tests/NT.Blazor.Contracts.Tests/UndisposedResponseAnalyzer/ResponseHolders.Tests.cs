using AwesomeAssertions;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.UndisposedResponseAnalyzer;

/// <summary>
///     NTBC0017: a response put into an array, a collection or a member of the class is followed to wherever it's read back out.
/// </summary>
public class ResponseHoldersTests {
    [Theory]
    [InlineData("var items = new[] { await downloads.DownloadAsync() }; items[0].Dispose();", "", "")]                                                          // an element of an array
    [InlineData("var items = new HttpResponseMessage[1]; items[0] = await downloads.DownloadAsync(); items[0].Dispose();", "", "")]                              // stored by index
    [InlineData("var items = new List<HttpResponseMessage>(); items[0] = await downloads.DownloadAsync(); Keep(items[0]);", "", "")]                              // an indexer of a list
    [InlineData("var items = new List<HttpResponseMessage> { await downloads.DownloadAsync() }; foreach (var each in items) { Keep(each); }", "", "")]            // each element handed on
    [InlineData("_kept = await downloads.DownloadAsync();", "private HttpResponseMessage? _kept;", "this._kept?.Dispose();")]                                    // the owner disposes it through this
    [InlineData("_kept = await downloads.DownloadAsync();", "private HttpResponseMessage? _kept;", "if (_kept != null) { _kept.Dispose(); }")]
    [InlineData("Kept = await downloads.DownloadAsync();", "private HttpResponseMessage? Kept { get; set; }", "Kept?.Dispose();")]                               // a property
    public async Task HolderDisposesWhatItHolds_ReportsNothing(string body, string members, string dispose) {
        // Arrange & Act
        var diagnostics = await ResponsePage.AnalyzeAsync(body, members, dispose);

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Theory]
    [InlineData("var items = new[] { await downloads.DownloadAsync() }; Console.WriteLine(items[0].StatusCode);", "", "")]                                          // only read
    [InlineData("var items = new HttpResponseMessage[1]; items[0] = await downloads.DownloadAsync(); Console.WriteLine(items[0].StatusCode);", "", "")]
    [InlineData("var items = new List<HttpResponseMessage> { await downloads.DownloadAsync() }; foreach (var each in items) { Console.WriteLine(each.StatusCode); }", "", "")]
    [InlineData("var items = await Task.WhenAll(downloads.DownloadAsync()); foreach (var each in items) { Console.WriteLine(each.StatusCode); }", "", "")]
    [InlineData("_kept = await downloads.DownloadAsync();", "private HttpResponseMessage? _kept;", "")]                                                               // owner never disposes it
    [InlineData("_kept = await downloads.DownloadAsync();", "private HttpResponseMessage? _kept;", "_kept = null;")]                                            // overwriting isn't disposing
    [InlineData("_kept = await downloads.DownloadAsync();", "private HttpResponseMessage? _kept; private void Replace(HttpResponseMessage response) { _kept = response; }", "Replace(_kept!);")] // handed back to itself
    // Holder has a field of the same name, which is another member
    [InlineData("Kept = await downloads.DownloadAsync();", "private HttpResponseMessage? Kept;", "new Holder().Kept?.Dispose();")]
    [InlineData("Kept = await downloads.DownloadAsync();", "private HttpResponseMessage? Kept { get; set; }", "new Holder().Kept?.Dispose();")]
    public async Task HolderNeverDisposesWhatItHolds_ReportsNTBC0017(string body, string members, string dispose) {
        // Arrange & Act
        var diagnostics = await ResponsePage.AnalyzeAsync(body, members, dispose);

        // Assert
        diagnostics.Should().ContainSingle().Which.Id.Should().Be("NTBC0017");
    }

    [Fact]
    public async Task FieldDisposedInAnotherPartOfTheClass_ReportsNothing() {
        // Arrange
        var first = ResponsePage.Page("_kept = await downloads.DownloadAsync();", "private HttpResponseMessage? _kept;", modifiers: "partial");
        const string Second = """
            namespace Demo.Downloads
            {
                public partial class Page
                {
                    private void Release() => _kept?.Dispose();
                }
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(new Generator.UndisposedResponseAnalyzer(), ResponsePage.Types, first, Second);

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Fact]
    public async Task FieldNeverDisposedInAnyPartOfTheClass_ReportsNTBC0017() {
        // Arrange
        var first = ResponsePage.Page("_kept = await downloads.DownloadAsync();", "private HttpResponseMessage? _kept;", modifiers: "partial");
        const string Second = """
            namespace Demo.Downloads
            {
                public partial class Page
                {
                    private void Release() => System.Console.WriteLine(_kept?.StatusCode);
                }
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(new Generator.UndisposedResponseAnalyzer(), ResponsePage.Types, first, Second);

        // Assert
        diagnostics.Should().ContainSingle().Which.Id.Should().Be("NTBC0017");
    }
}