using Asp.Versioning;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Net;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ApiVersions;

/// <summary>
///     A contract that declares no version of its own is versioned as soon as one of its methods declares, maps to, or opts out of one.
/// </summary>
public class MethodVersionsTests {

    [Theory]
    [InlineData("[NTApiVersion(\"1.0\")]", "/api/things?api-version=1.0", HttpStatusCode.OK)]
    [InlineData("[NTApiVersion(\"1.0\")]", "/api/things?api-version=2.0", HttpStatusCode.BadRequest)]  // only the declared version is served
    [InlineData("[NTApiVersionNeutral]", "/api/things", HttpStatusCode.OK)]                           // no version needed
    [InlineData("[MapToApiVersion(\"1.0\")]", "/api/things?api-version=1.0", HttpStatusCode.OK)]
    [InlineData("[MapToApiVersion(\"1.0\")]", "/api/things?api-version=3.0", HttpStatusCode.BadRequest)]
    public async Task UnversionedContractWithAVersionedMethod_ServesOnlyWhatTheMethodSays(string methodAttribute, string url, HttpStatusCode expected) {
        // Arrange
        var assembly = GeneratorHarness.CompileAndLoad($$"""
            namespace Demo.MethodVersions
            {
                using System.Threading.Tasks;
                using Asp.Versioning;
                using NT.Blazor.Contracts;

                public interface IThings
                {
                    {{methodAttribute}}
                    [NTHttpGet("/api/things")] Task<string> ListAsync();
                }

                [GenerateEndpoints]
                public class Things : IThings
                {
                    public Task<string> ListAsync() => Task.FromResult("list");
                }
            }
            """);
        await using var app = await TestHost.StartAsync(assembly, services => services.AddApiVersioning(o => o.ApiVersionReader = new QueryStringApiVersionReader()));

        // Act
        using var response = await TestHost.Client(app).GetAsync(url, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.Should().Be(expected);
    }

    [Fact]
    public async Task UnversionedMethodBesideAVersionedOne_IsServedWithoutAVersion() {
        // Arrange
        var assembly = GeneratorHarness.CompileAndLoad("""
            namespace Demo.MixedVersions
            {
                using System.Threading.Tasks;
                using NT.Blazor.Contracts;

                public interface IThings
                {
                    [NTApiVersion("1.0")]
                    [NTHttpGet("/api/things")] Task<string> ListAsync();
                    [NTHttpGet("/api/count")] Task<int> CountAsync();
                }

                [GenerateEndpoints]
                public class Things : IThings
                {
                    public Task<string> ListAsync() => Task.FromResult("list");
                    public Task<int> CountAsync() => Task.FromResult(3);
                }
            }
            """);
        await using var app = await TestHost.StartAsync(assembly, services => services.AddApiVersioning(o => o.ApiVersionReader = new QueryStringApiVersionReader()));

        // Act
        var count = await TestHost.Client(app).GetStringAsync("/api/count", TestContext.Current.CancellationToken);

        // Assert
        count.Should().Be("3");
    }
}