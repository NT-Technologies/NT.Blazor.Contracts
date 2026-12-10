using AwesomeAssertions;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Reflection;
using Xunit;

namespace NT.Blazor.Contracts.Tests.EndpointAttributes;

/// <summary>
///     Attributes on a [GenerateEndpoints] class and its methods, applied to the generated endpoints as a controller would apply them.
/// </summary>
public class ConventionsTests {
    private static readonly Lazy<Assembly> _assembly = new(() => GeneratorHarness.CompileAndLoad(_reports));

    // A [ResponseCache] whose settings come from a named MvcOptions profile
    private static readonly Lazy<Assembly> _profiled = new(() => GeneratorHarness.CompileAndLoad("""
        namespace Demo.Profiled
        {
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Mvc;
            using NT.Blazor.Contracts;

            public interface IProfiled
            {
                [NTHttpGet("/profiled")] Task<int> GetAsync();
            }

            [GenerateEndpoints, ResponseCache(CacheProfileName = "Short")]
            public class Profiled : IProfiled
            {
                public Task<int> GetAsync() => Task.FromResult(1);
            }
        }
        """));

    private const string _reports = """
        namespace Demo.Attributes
        {
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Mvc;
            using Microsoft.AspNetCore.Routing;
            using NT.Blazor.Contracts;

            public interface IReports
            {
                [NTHttpGet("/reports/{id}")] Task<int> GetAsync(int id);
                [NTHttpGet("/reports/cached")] Task<int> CachedAsync();
                [NTHttpGet("/reports/fresh")] Task<int> FreshAsync();
            }

            // MVC filters, which only controllers run
            public class AuditAttribute : Microsoft.AspNetCore.Mvc.Filters.ActionFilterAttribute { }
            public class Audit : Microsoft.AspNetCore.Mvc.Filters.IActionFilter
            {
                public void OnActionExecuting(Microsoft.AspNetCore.Mvc.Filters.ActionExecutingContext context) { }
                public void OnActionExecuted(Microsoft.AspNetCore.Mvc.Filters.ActionExecutedContext context) { }
            }

            // Controller leftovers: the contract's routes replace [ApiController], [Route] and [HttpGet]
            [GenerateEndpoints, Tags("Reporting"), ResponseCache(Duration = 60), ApiController, Route("api/[controller]")]
            public class Reports : IReports
            {
                [HttpGet("{id}"), EndpointSummary("Gets one report"), EndpointName("Get report")]
                public Task<int> GetAsync(int id) => Task.FromResult(id);

                public Task<int> CachedAsync() => Task.FromResult(1);

                [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
                public Task<int> FreshAsync() => Task.FromResult(2);
            }
        }
        """;

    [Fact]
    public void AttributesWithAnEndpointEquivalent_ReportNoDiagnostics() {
        // Arrange & Act
        var result = GeneratorHarness.Run(_reports);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        result.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public async Task EndpointSummaryOnTheImplementation_IsEndpointMetadata() {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);

        // Act
        var summary = Find(app, "/reports/{id}").Metadata.GetMetadata<IEndpointSummaryMetadata>()?.Summary;

        // Assert
        summary.Should().Be("Gets one report");
    }

    [Fact]
    public async Task EndpointNameOnTheImplementation_NamesTheEndpoint() {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);

        // Act
        var name = Find(app, "/reports/{id}").Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName;

        // Assert
        name.Should().Be("Get report");
    }

    [Fact]
    public async Task TagsOnTheClass_ReplaceTheDefaultClassTag() {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);

        // Act
        var tags = Find(app, "/reports/cached").Metadata.GetOrderedMetadata<ITagsMetadata>().SelectMany(t => t.Tags);

        // Assert
        tags.Should().Equal("Reporting");
    }

    [Fact]
    public async Task ControllerRoutingAttributes_AreLeftOffTheEndpoints() {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);

        // Act
        var routing = Find(app, "/reports/{id}").Metadata.Where(m => m is IRouteTemplateProvider or IActionHttpMethodProvider or Microsoft.AspNetCore.Mvc.Infrastructure.IApiBehaviorMetadata);

        // Assert
        routing.Should().BeEmpty();
    }

    [Theory]
    [InlineData("/reports/cached", "public,max-age=60", "")]         // the class's [ResponseCache]
    [InlineData("/reports/fresh", "no-store,no-cache", "no-cache")]  // the method's overrides it
    public async Task ResponseCache_SetsTheHeadersMvcWould(string url, string cacheControl, string pragma) {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);

        // Act
        using var response = await TestHost.Client(app).GetAsync(url, TestContext.Current.CancellationToken);

        // Assert
        response.EnsureSuccessStatusCode();
        response.Headers.NonValidated["Cache-Control"].ToString().Should().Be(cacheControl);
        response.Headers.Pragma.ToString().Should().Be(pragma);
    }

    [Fact]
    public async Task ResponseCacheForASignedInUser_IsPrivate() {
        // Arrange: the class's [ResponseCache(Duration = 60)] would make the response public
        await using var app = await TestHost.StartAsync(_assembly.Value);

        // Act
        using var response = await TestHost.Client(app, user: "ann").GetAsync("/reports/cached", TestContext.Current.CancellationToken);

        // Assert: a shared cache mustn't keep one user's response for another
        response.EnsureSuccessStatusCode();
        response.Headers.NonValidated["Cache-Control"].ToString().Should().Be("private,max-age=60");
    }

    [Fact]
    public async Task ResponseCacheProfile_ComesFromMvcOptions() {
        // Arrange
        await using var app = await TestHost.StartAsync(_profiled.Value, services => services.Configure<MvcOptions>(o => o.CacheProfiles["Short"] = new CacheProfile { Duration = 5 }));

        // Act
        using var response = await TestHost.Client(app).GetAsync("/profiled", TestContext.Current.CancellationToken);

        // Assert
        response.Headers.NonValidated["Cache-Control"].ToString().Should().Be("public,max-age=5");
    }

    [Fact]
    public async Task ResponseCacheProfileWithoutADuration_FailsAtStartup() {
        // Arrange: a profile with nothing to put in max-age
        var act = () => TestHost.StartAsync(_profiled.Value, services => services.Configure<MvcOptions>(o => o.CacheProfiles["Short"] = new CacheProfile { Location = ResponseCacheLocation.Client }));

        // Act & Assert: MapNTContracts throws, rather than every request once routing builds the endpoint
        (await act.Should().ThrowAsync<TargetInvocationException>()).WithInnerException<InvalidOperationException>().WithMessage("*needs a Duration*");
    }

    [Theory]
    [InlineData("[ServiceFilter(typeof(Audit))] public Task<int> CachedAsync", "[ServiceFilterAttribute] on 'Reports.CachedAsync'")]
    [InlineData("[Audit] public Task<int> CachedAsync", "[AuditAttribute] on 'Reports.CachedAsync'")]
    [InlineData("[GenerateEndpoints, Audit", "[AuditAttribute] on 'Reports'")]
    [InlineData("[IgnoreAntiforgeryToken] public Task<int> CachedAsync", "[IgnoreAntiforgeryTokenAttribute] on 'Reports.CachedAsync'")] // MVC's antiforgery opt-out
    public void MvcOnlyFilter_ReportsNTBC0016Warning(string declaration, string expected) {
        // Arrange
        var source = _reports
            .Replace(declaration.Contains("GenerateEndpoints") ? "[GenerateEndpoints" : "public Task<int> CachedAsync", declaration);

        // Act
        var result = GeneratorHarness.Run(source);

        // Assert
        var diagnostic = result.GeneratorDiagnostics.Should().ContainSingle(d => d.Id == "NTBC0016").Subject;
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Warning);
        diagnostic.GetMessage().Should().Contain(expected);
        result.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void EndpointNameOnTheImplementation_ResolvesAnNTBC0007Clash() {
        // Arrange: both contracts' GetAsync would be named "Get"
        var other = """
            namespace Demo.Other
            {
                using System.Threading.Tasks;
                using Microsoft.AspNetCore.Routing;
                using NT.Blazor.Contracts;

                public interface IOther
                {
                    [NTHttpGet("/other/{id}")] Task<int> GetAsync(int id);
                }

                [GenerateEndpoints]
                public class Other : IOther
                {
                    [EndpointName("Get other")] public Task<int> GetAsync(int id) => Task.FromResult(id);
                }
            }
            """;

        // Act
        var result = GeneratorHarness.Run(_reports.Replace("EndpointName(\"Get report\")", "EndpointName(\"Get\")"), other);

        // Assert
        result.GeneratorDiagnostics.Should().NotContain(d => d.Id == "NTBC0007");
    }

    private static RouteEndpoint Find(Microsoft.AspNetCore.Builder.WebApplication app, string route) =>
        app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().Single(e => e.RoutePattern.RawText == route);
}