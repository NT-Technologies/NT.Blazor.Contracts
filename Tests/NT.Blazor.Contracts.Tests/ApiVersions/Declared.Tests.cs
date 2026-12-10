using Asp.Versioning;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using NT.Blazor.Contracts.Tests.Infrastructure;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ApiVersions;

/// <summary>
///     Versions declared on the contract and on methods, as the server reports them.
/// </summary>
public class DeclaredTests {
    private const string _source = """
        namespace Demo.Declared
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            [NTApiVersion("1.0", Deprecated = false), NTApiVersion("2.0")]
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

    private const string _methodSource = """
        namespace Demo.DeclaredOnMethod
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            [NTApiVersion("1.0")]
            public interface IThings
            {
                [NTHttpGet("/api/things/next"), NTApiVersion("3.0", Deprecated = true)] Task<string> NextAsync();
            }

            [GenerateEndpoints]
            public class Things : IThings
            {
                public Task<string> NextAsync() => Task.FromResult("next");
            }
        }
        """;

    [Fact]
    public async Task VersionDeclaredNotDeprecated_IsReportedSupported() {
        // Arrange
        var assembly = GeneratorHarness.CompileAndLoad(_source);
        await using var app = await TestHost.StartAsync(assembly, services => services.AddApiVersioning(o => {
            o.ReportApiVersions = true;
            o.ApiVersionReader = new QueryStringApiVersionReader();
        }));

        // Act
        using var response = await TestHost.Client(app).GetAsync("/api/things?api-version=1.0", TestContext.Current.CancellationToken);

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        response.Headers.GetValues("api-supported-versions").Single().Should().Be("1.0, 2.0");
        response.Headers.Contains("api-deprecated-versions").Should().BeFalse();
    }

    [Fact]
    public async Task VersionDeclaredDeprecatedOnAMethod_IsReportedDeprecatedForThatEndpoint() {
        // Arrange
        var assembly = GeneratorHarness.CompileAndLoad(_methodSource);
        await using var app = await TestHost.StartAsync(assembly, services => services.AddApiVersioning(o => {
            o.ReportApiVersions = true;
            o.ApiVersionReader = new QueryStringApiVersionReader();
        }));

        // Act
        using var response = await TestHost.Client(app).GetAsync("/api/things/next?api-version=3.0", TestContext.Current.CancellationToken);

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        response.Headers.GetValues("api-deprecated-versions").Single().Should().Be("3.0");
    }
}