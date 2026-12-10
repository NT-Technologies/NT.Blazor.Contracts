using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ApiVersions;

/// <summary>
///     Deprecated = true on a declared version makes the server report that version as deprecated.
/// </summary>
public class IsDeprecatedTests {
    private const string _source = """
        namespace Demo.Deprecated
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            [NTApiVersion("1.0", Deprecated = true), NTApiVersion("2.0")]
            public interface IThings
            {
                [NTHttpGet("/api/things")] Task<string> ListAsync();
            }

            [GenerateEndpoints]
            public class Things : IThings
            {
                public Task<string> ListAsync() => Task.FromResult("list");
            }
        }
        """;

    [Fact]
    public void DeprecatedVersion_EmitsHasDeprecatedApiVersionOnlyForThatVersion() {
        // Arrange & Act
        var result = GeneratorHarness.Run(_source);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        var server = result.Source("NT.Blazor.Contracts.Server.g.cs");
        server.Split("HasDeprecatedApiVersion(").Length.Should().Be(2);
        server.Split("HasApiVersion(").Length.Should().Be(2);
    }

    [Fact]
    public async Task DeprecatedVersion_IsReportedDeprecatedAndOnlyTheOtherVersionSupported() {
        // Arrange
        var assembly = GeneratorHarness.CompileAndLoad(_source);
        await using var app = await TestHost.StartAsync(assembly, services => services.AddApiVersioning(o => o.ReportApiVersions = true));

        // Act
        var response = await TestHost.Client(app).GetAsync("/api/things?api-version=1.0", TestContext.Current.CancellationToken);

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        response.Headers.GetValues("api-deprecated-versions").Single().Should().Be("1.0");
        response.Headers.GetValues("api-supported-versions").Single().Should().Be("2.0");
    }
}