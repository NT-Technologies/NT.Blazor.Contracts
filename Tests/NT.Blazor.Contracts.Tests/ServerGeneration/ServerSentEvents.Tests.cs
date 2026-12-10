using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Reflection;
using System.Text.Json;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ServerGeneration;

/// <summary>
///     A contract method returning IAsyncEnumerable streams its items to the caller as server-sent events.
/// </summary>
public class ServerSentEventsTests {
    private static readonly Lazy<Assembly> _assembly = new(() => GeneratorHarness.CompileAndLoad("""
        namespace Demo.Streaming
        {
            using System.Collections.Generic;
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IStreaming
            {
                /// <returns>The numbers, one event each.</returns>
                [NTHttpGet("/numbers")] Task<IAsyncEnumerable<int>> NumbersAsync();
            }

            [GenerateEndpoints]
            public class Streaming : IStreaming
            {
                public Task<IAsyncEnumerable<int>> NumbersAsync() => Task.FromResult(Numbers());

                private static async IAsyncEnumerable<int> Numbers()
                {
                    yield return 1;
                    await Task.Yield();
                    yield return 2;
                }
            }
        }
        """));

    [Fact]
    public async Task IAsyncEnumerableResult_StreamsEachItemAsAnEvent() {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);

        // Act
        using var response = await TestHost.Client(app).GetAsync("/numbers", TestContext.Current.CancellationToken);

        // Assert
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/event-stream");
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.Replace("\r\n", "\n").Should().Contain("data: 1\n").And.Contain("data: 2\n");
    }

    [Fact]
    public async Task IAsyncEnumerableResult_IsDocumentedAsAnEventStream() {
        // Arrange
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddAuthorization();
        builder.Services.AddOpenApi();
        GeneratorHarness.InvokeStatic(_assembly.Value, TestHost.ServerRegistration, "AddNTContracts", builder.Services);
        await using var app = builder.Build();
        app.MapOpenApi();
        GeneratorHarness.InvokeStatic(_assembly.Value, TestHost.ServerRegistration, "MapNTContracts", app);
        await app.StartAsync(TestContext.Current.CancellationToken);

        // Act
        using var document = JsonDocument.Parse(await app.GetTestClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken));

        // Assert
        var ok = document.RootElement.GetProperty("paths").GetProperty("/numbers").GetProperty("get").GetProperty("responses").GetProperty("200");
        ok.GetProperty("content").EnumerateObject().Select(c => c.Name).Should().Equal("text/event-stream");
    }
}