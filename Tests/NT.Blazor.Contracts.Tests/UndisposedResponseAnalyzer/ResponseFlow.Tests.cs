using AwesomeAssertions;
using Xunit;

namespace NT.Blazor.Contracts.Tests.UndisposedResponseAnalyzer;

/// <summary>
///     NTBC0017: the response is followed through conditional access, branches of expressions, delegates, local functions and recursion, to wherever it's disposed or dropped.
/// </summary>
public class ResponseFlowTests {
    [Theory]
    [InlineData("(await downloads.DownloadAsync())?.Dispose();", "")]
    [InlineData("using var response = (await downloads.DownloadAsync())?.EnsureSuccessStatusCode();", "")]                                                        // handed on by ?.
    [InlineData("var response = (await downloads.DownloadAsync())?.EnsureSuccessStatusCode(); response?.Dispose();", "")]
    [InlineData("using (await downloads.DownloadAsync()) { }", "")]                                                                                                // the resource of a using
    [InlineData("var flag = Environment.TickCount > 0; using var response = flag ? await downloads.DownloadAsync() : null;", "")]                                 // an arm of ?:
    [InlineData("using var response = (await downloads.DownloadAsync()) ?? new HttpResponseMessage();", "")]                                                        // the left of ??
    [InlineData("var flag = Environment.TickCount > 0; using var response = flag switch { true => await downloads.DownloadAsync(), _ => null };", "")]            // an arm of a switch expression
    [InlineData("Func<Task<HttpResponseMessage>> send = () => downloads.DownloadAsync(); using var response = await send();", "")]                                // returned by a lambda whose caller disposes
    [InlineData("async Task<HttpResponseMessage> Local() { return await downloads.DownloadAsync(); } using var response = await Local();", "")]                  // returned by a local function
    [InlineData("Drain(await downloads.DownloadAsync(), 2);", "private static void Drain(HttpResponseMessage response, int times) { if (times > 0) Drain(response, times - 1); else response.Dispose(); }")]
    public async Task ResponseReachesADisposal_ReportsNothing(string body, string members) {
        // Arrange & Act
        var diagnostics = await ResponsePage.AnalyzeAsync(body, members);

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Theory]
    [InlineData("(await downloads.DownloadAsync())?.EnsureSuccessStatusCode();", "")]                                                                              // handed on, then dropped
    [InlineData("var code = (await downloads.DownloadAsync())?.StatusCode;", "")]                                                                                  // only read
    [InlineData("var flag = Environment.TickCount > 0; var response = flag ? await downloads.DownloadAsync() : null; Console.WriteLine(response);", "")]
    [InlineData("var response = (await downloads.DownloadAsync()) ?? new HttpResponseMessage(); Console.WriteLine(response);", "")]
    [InlineData("var flag = Environment.TickCount > 0; var response = flag switch { true => await downloads.DownloadAsync(), _ => null }; Console.WriteLine(response);", "")]
    [InlineData("Func<Task<HttpResponseMessage>> send = () => downloads.DownloadAsync(); await send();", "")]                                                      // the caller of the lambda drops it
    [InlineData("async Task<HttpResponseMessage> Local() { return await downloads.DownloadAsync(); } await Local();", "")]                                         // the caller of the local function drops it
    [InlineData("Spin(await downloads.DownloadAsync(), 2);", "private static void Spin(HttpResponseMessage response, int times) { if (times > 0) Spin(response, times - 1); }")] // passed down a recursion, never disposed
    public async Task ResponseIsDropped_ReportsNTBC0017(string body, string members) {
        // Arrange & Act
        var diagnostics = await ResponsePage.AnalyzeAsync(body, members);

        // Assert
        diagnostics.Should().ContainSingle().Which.Id.Should().Be("NTBC0017");
    }
}