using Microsoft.CodeAnalysis;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NT.Blazor.Contracts.Tests.UndisposedResponseAnalyzer;

/// <summary>
///     Runs the analyzer over a class whose RunAsync body, extra members and Dispose body come from the test.
/// </summary>
internal static class ResponsePage {
    public const string Types = """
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

            public class Holder
            {
                public HttpResponseMessage? Kept;
            }
        }
        """;

    public static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string body, string members = "", string dispose = "") =>
        await GeneratorHarness.AnalyzeAsync(new Generator.UndisposedResponseAnalyzer(), Types, Page(body, members, dispose));

    public static string Page(string body, string members = "", string dispose = "", string modifiers = "") => $$"""
        namespace Demo.Downloads
        {
            using System;
            using System.Collections.Generic;
            using System.Net.Http;
            using System.Threading.Tasks;

            public {{modifiers}} class Page : IDisposable
            {
                {{members}}

                public async Task<HttpResponseMessage?> RunAsync(IDownloads downloads)
                {
                    {{body}}
                    return null;
                }

                public void Dispose()
                {
                    {{dispose}}
                }

                private static void Keep(HttpResponseMessage response) => response.Dispose();

                private static HttpResponseMessage Echo(HttpResponseMessage response) => response;

                private static Task<HttpResponseMessage> Fetch(IDownloads downloads) => downloads.DownloadAsync();
            }
        }
        """;
}