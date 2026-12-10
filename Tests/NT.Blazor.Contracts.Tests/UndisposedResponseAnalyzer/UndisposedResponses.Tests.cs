using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.UndisposedResponseAnalyzer;

/// <summary>
///     NTBC0017: a contract call whose HttpResponseMessage, still streaming its body, is never disposed on some path the analyzer can see.
/// </summary>
public class UndisposedResponsesTests {

    [Theory]
    [InlineData("await downloads.DownloadAsync();")]                                                                     // discarded
    [InlineData("_ = await downloads.DownloadAsync();")]
    [InlineData("var response = await downloads.DownloadAsync(); Console.WriteLine(response.StatusCode);")]               // only read
    [InlineData("var response = await downloads.DownloadAsync(); if (response != null) { }")]
    [InlineData("var response = await downloads.DownloadAsync(); response.EnsureSuccessStatusCode();")]
    [InlineData("var ok = (await downloads.DownloadAsync()).IsSuccessStatusCode;")]
    [InlineData("var response = await client.DownloadAsync().ConfigureAwait(false); Console.WriteLine(response.Version);")] // through the generated client
    [InlineData("var response = await downloads.DownloadAsync(); Console.WriteLine(response);")]                          // passed to a method outside the compilation
    [InlineData("Ignore(await downloads.DownloadAsync());")]                                                             // passed to a method that doesn't dispose it
    [InlineData("Echo(await downloads.DownloadAsync());")]                                                               // passed through a method, then dropped
    [InlineData("_ignored = await downloads.DownloadAsync();")]                                                          // stored in a field its type never disposes
    [InlineData("var list = new List<HttpResponseMessage> { await downloads.DownloadAsync() };")]                        // added to a list nobody empties
    [InlineData("downloads.DownloadAsync();")]                                                                            // never awaited
    [InlineData("_ = downloads.DownloadAsync();")]
    [InlineData("var task = downloads.DownloadAsync(); await task; task.Dispose();")]                                    // the task disposed, not the response
    [InlineData("var task = downloads.DownloadAsync(); var response = await task; Console.WriteLine(response.StatusCode);")] // awaited later
    [InlineData("var response = downloads.DownloadAsync().Result; Console.WriteLine(response.StatusCode);")]               // blocked on
    [InlineData("var response = downloads.DownloadAsync().GetAwaiter().GetResult(); Console.WriteLine(response.StatusCode);")]
    [InlineData("var tasks = new[] { downloads.DownloadAsync() }; Console.WriteLine(tasks.Length);")]                      // an array nobody hands on
    [InlineData("Func<Task> handler = () => downloads.DownloadAsync(); await handler();")]                                // an event handler's delegate drops it
    [InlineData("await Fetch(downloads);")]                                                                               // a method returning a contract response
    public async Task ResponseNeverDisposed_ReportsNTBC0017Warning(string body) {
        // Arrange & Act
        var diagnostics = await Analyze(body);

        // Assert
        var diagnostic = diagnostics.Should().ContainSingle().Subject;
        diagnostic.Id.Should().Be("NTBC0017");
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Warning);
    }

    [Theory]
    [InlineData("using var response = await downloads.DownloadAsync();")]
    [InlineData("using (var response = await downloads.DownloadAsync()) { }")]
    [InlineData("using var response = (await downloads.DownloadAsync()).EnsureSuccessStatusCode();")]
    [InlineData("var response = await downloads.DownloadAsync(); response.Dispose();")]
    [InlineData("var response = await downloads.DownloadAsync(); response?.Dispose();")]
    [InlineData("HttpResponseMessage response; response = await downloads.DownloadAsync(); using (response) { }")]
    [InlineData("return await downloads.DownloadAsync();")]                                                              // returned: the caller is checked
    [InlineData("Keep(await downloads.DownloadAsync());")]                                                               // passed to a method that disposes it
    [InlineData("Track(await downloads.DownloadAsync());")]                                                              // ... as an IDisposable
    [InlineData("Close(await downloads.DownloadAsync());")]                                                              // ... as an object
    [InlineData("using var response = Echo(await downloads.DownloadAsync());")]                                         // passed through a method, then disposed
    [InlineData("_last = await downloads.DownloadAsync();")]                                                             // stored in a field its type disposes
    [InlineData("_pending = downloads.DownloadAsync();")]                                                                // ... as a task
    [InlineData("var list = new List<HttpResponseMessage>(); list.Add(await downloads.DownloadAsync()); Track(list[0]);")] // added to a list, then disposed
    [InlineData("var list = new List<HttpResponseMessage> { await downloads.DownloadAsync() }; foreach (var each in list) { each.Dispose(); }")]
    [InlineData("foreach (var each in await Task.WhenAll(downloads.DownloadAsync(), downloads.DownloadAsync())) { each.Dispose(); }")] // a params array of tasks
    [InlineData("foreach (var each in await Task.WhenAll<HttpResponseMessage>([downloads.DownloadAsync()])) { each.Dispose(); }")] // a collection expression of tasks
    [InlineData("var task = downloads.DownloadAsync(); using var response = await task;")]                             // awaited later
    [InlineData("using var response = downloads.DownloadAsync().Result;")]                                               // blocked on
    [InlineData("using var response = await Retry(() => downloads.DownloadAsync());")]                                  // a delegate whose caller disposes the result
    [InlineData("using var response = await Fetch(downloads);")]                                                         // a method returning a contract response
    [InlineData("var other = await new HttpClient().GetAsync(\"https://example.test/\");")]                            // not a contract method
    public async Task ResponseDisposed_ReportsNothing(string body) {
        // Arrange & Act
        var diagnostics = await Analyze(body);

        // Assert
        diagnostics.Should().BeEmpty();
    }

    [Fact]
    public async Task UndisposedResponse_MessageNamesTheContractMethod() {
        // Arrange & Act
        var diagnostic = (await Analyze("await downloads.DownloadAsync();")).Single();

        // Assert
        diagnostic.GetMessage().Should().Contain("'IDownloads.DownloadAsync'").And.Contain("using");
        diagnostic.Location.SourceTree!.ToString().Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length).Should().Be("downloads.DownloadAsync()");
    }

    // Page owns _last and _pending (its Dispose disposes them) but not _ignored; the helpers below it dispose, drop, or pass back what they're given
    private static async Task<IReadOnlyList<Diagnostic>> Analyze(string body) => await GeneratorHarness.AnalyzeAsync(new Generator.UndisposedResponseAnalyzer(), $$"""
        namespace Demo.Downloads
        {
            using System;
            using System.Collections.Generic;
            using System.Net.Http;
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IDownloads
            {
                [NTHttpGet("/download")] Task<HttpResponseMessage> DownloadAsync();
            }

            [GenerateHttpClient]
            public partial class Downloads : IDownloads { }

            public class Page : IDisposable
            {
                private HttpResponseMessage? _last;
                private HttpResponseMessage? _ignored;
                private Task<HttpResponseMessage>? _pending;

                public async Task<HttpResponseMessage?> RunAsync(IDownloads downloads, Downloads client)
                {
                    {{body}}
                    return null;
                }

                public void Dispose()
                {
                    _last?.Dispose();
                    _pending?.Result.Dispose();
                }

                private static void Keep(HttpResponseMessage response) => response.Dispose();

                private static void Track(IDisposable disposable) => disposable.Dispose();

                private static void Close(object value) => (value as IDisposable)?.Dispose();

                private static void Ignore(HttpResponseMessage response) => Console.WriteLine(response.StatusCode);

                private static HttpResponseMessage Echo(HttpResponseMessage response) => response;

                private static Task<HttpResponseMessage> Retry(Func<Task<HttpResponseMessage>> send) => send();

                private static Task<HttpResponseMessage> Fetch(IDownloads downloads) => downloads.DownloadAsync();
            }
        }
        """);
}