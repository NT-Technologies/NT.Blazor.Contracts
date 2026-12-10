using AwesomeAssertions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ContractsGenerator;

/// <summary>
///     The generated endpoints, the authorization decorator for in-process calls, the permission checks, and the server diagnostics.
/// </summary>
public class ServerTests {
    private static readonly Lazy<Assembly> _assembly = new(() => GeneratorHarness.CompileAndLoad(TestSources.Shared, TestSources.Server));

    private const string _customAuthorization = """
        namespace Demo.Custom
        {
            using System;
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;
            using Microsoft.AspNetCore.Authorization;

            public enum Level { Low, High = -1 }

            // Constructor arguments cover arrays, enums and typeof; named arguments cover properties
            public sealed class RequireAttribute(string[] roles, Level level, Type marker) : Attribute, IAuthorizeData
            {
                public string? Policy { get; set; }
                public string? Roles { get; set; } = string.Join(",", roles);
                public string? AuthenticationSchemes { get; set; }
                public Level Level { get; } = level;
                public Type Marker { get; } = marker;
            }

            public interface ICustomRepository
            {
                [NTHttpGet("/api/custom"), Require(new[] { "A", "B" }, Level.High, typeof(int), Policy = "P")]
                Task<int> GetAsync();
            }

            [NT.Blazor.Contracts.GenerateEndpoints]
            public class CustomRepository : ICustomRepository
            {
                public Task<int> GetAsync() => Task.FromResult(1);
            }
        }
        """;

    private const string _otherRepository = """
        namespace Demo.Other
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;

            public interface IOtherRepository
            {
                [NTHttpGet("/api/other/{id}")]
                Task<int> GetAsync(int id);

                [NTHttpGet("/api/other/report")]
                Task<string> ExportHTMLReportAsync();
            }

            [NT.Blazor.Contracts.GenerateEndpoints]
            public class OtherRepository : IOtherRepository
            {
                public Task<int> GetAsync(int id) => Task.FromResult(id);

                public Task<string> ExportHTMLReportAsync() => Task.FromResult("");
            }
        }
        """;

    [Theory]
    [InlineData("anonymous", "GetAsync")]     // [AllowAnonymous]
    [InlineData("member", "CountAsync")]      // interface-level [NTAuthorize]
    [InlineData("admin", "SaveAsync")]        // method-level policy
    public async Task DecoratorCallAllowedByTheRules_Runs(string user, string method) {
        // Arrange & Act
        var act = () => CallThroughDecorator(user, method);

        // Assert
        await act.Should().NotThrowAsync();
    }

    [Theory]
    [InlineData("anonymous", "CountAsync")]   // interface-level [NTAuthorize]
    [InlineData("member", "SaveAsync")]       // method-level policy
    [InlineData("anonymous", "DeleteAsync")]  // [ExcludeEndpoint] methods are still protected
    public async Task DecoratorCallDeniedByTheRules_ThrowsUnauthorizedAccess(string user, string method) {
        // Arrange & Act
        var act = () => CallThroughDecorator(user, method);

        // Assert
        await act.Should().ThrowExactlyAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task MapNTContracts_NamesEveryEndpoint() {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);

        // Act
        var names = app.Services.GetRequiredService<EndpointDataSource>().Endpoints.Select(e => e.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName);

        // Assert: method names without Async, or [DisplayName]
        names.Order().Should().Equal("Count items", "Find", "Get", "Save", "Search");
    }

    [Theory]
    [InlineData("GET", "/api/my/5", null, null, HttpStatusCode.OK)]                       // [AllowAnonymous]
    [InlineData("GET", "/api/my/count?q=abc", null, null, HttpStatusCode.Unauthorized)]   // interface-level [NTAuthorize]
    [InlineData("POST", "/api/my", "member", null, HttpStatusCode.Forbidden)]             // method-level policy
    [InlineData("POST", "/api/my", "admin", "Admin", HttpStatusCode.OK)]
    [InlineData("DELETE", "/api/my/1", "admin", "Admin", HttpStatusCode.MethodNotAllowed)] // [ExcludeEndpoint]: no endpoint
    public async Task RequestUnderTheAuthorizationRules_AnswersWithTheExpectedStatus(string method, string url, string? user, string? role, HttpStatusCode expected) {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);
        using var request = new HttpRequestMessage(new HttpMethod(method), url) { Content = method == "POST" ? JsonContent.Create(new { id = 1, name = "x" }) : null };

        // Act
        using var response = await TestHost.Client(app, user, role).SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.Should().Be(expected);
    }

    [Theory]
    [InlineData("/api/my/5", "\"id\":5")]                       // route parameter
    [InlineData("/api/my?term=abc&page=2", "\"name\":\"abc\"")] // [NTQuery] object flattened into the query string
    [InlineData("/api/my?term=abc&page=2", "\"id\":2")]
    public async Task GetRequest_BindsItsParametersFromRouteAndQuery(string url, string expected) {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);

        // Act
        var json = await TestHost.Client(app, "member").GetStringAsync(url, TestContext.Current.CancellationToken);

        // Assert
        json.Should().Contain(expected);
    }

    [Fact]
    public async Task AliasedQueryParameter_BindsFromItsAlias() {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);

        // Act: CountAsync([NTAliasAs("q")] string? filter) returns the filter's length
        var count = await TestHost.Client(app, "member").GetStringAsync("/api/my/count?q=abc", TestContext.Current.CancellationToken);

        // Assert
        count.Should().Be("3");
    }

    [Fact]
    public async Task PostRequest_BindsTheBodyParameterFromJson() {
        // Arrange
        await using var app = await TestHost.StartAsync(_assembly.Value);

        // Act
        using var response = await TestHost.Client(app, "admin", "Admin").PostAsJsonAsync("/api/my", new { id = 4, name = "posted" }, TestContext.Current.CancellationToken);

        // Assert: SaveAsync echoes the item it received
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Contain("\"name\":\"posted\"");
    }

    [Fact]
    public void ValidServer_GeneratesWithoutDiagnosticsOrErrors() {
        // Arrange & Act
        var result = GeneratorHarness.Run(TestSources.Shared, TestSources.Server);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        result.CompilationErrors.Should().BeEmpty();
    }

    [Fact]
    public void GeneratedSources_HaveNoUsingDirectives() {
        // Arrange & Act
        var result = GeneratorHarness.Run(TestSources.Shared, TestSources.Server);

        // Assert: generated code is fully qualified with global::
        result.GeneratedSources.Values.Should().NotContain(generated => Regex.IsMatch(generated, @"^\s*using\s", RegexOptions.Multiline));
    }

    [Fact]
    public void AllowAnonymousMethod_GetsNoPermissionCheck() {
        // Arrange & Act
        var permissions = _assembly.Value.GetType("Demo.Shared.MyRepositoryPermissions", throwOnError: true)!;

        // Assert
        permissions.GetMethod("CanGetAsync").Should().BeNull();
    }

    [Theory]
    [InlineData("anonymous", "CanCountAsync", false)] // interface-level [NTAuthorize]
    [InlineData("member", "CanCountAsync", true)]
    [InlineData("member", "CanSaveAsync", false)]     // method-level policy
    [InlineData("admin", "CanSaveAsync", true)]
    [InlineData("anonymous", "CanDeleteAsync", false)] // [ExcludeEndpoint] methods are callable in-process, so they get a check too
    public async Task PermissionCheck_FollowsTheInterfaceRules(string user, string check, bool expected) {
        // Arrange
        var contract = _assembly.Value.GetType("Demo.Shared.IMyRepository", throwOnError: true)!;
        var permissions = _assembly.Value.GetType("Demo.Shared.MyRepositoryPermissions", throwOnError: true)!;
        await using var provider = TestHost.BuildServices(_assembly.Value, User(user));
        await using var scope = provider.CreateAsyncScope();
        var authorizer = scope.ServiceProvider.GetRequiredService(typeof(IContractAuthorizer<>).MakeGenericType(contract));

        // Act
        var allowed = await (Task<bool>)permissions.GetMethod(check)!.Invoke(null, [authorizer])!;

        // Assert
        allowed.Should().Be(expected);
    }

    [Fact]
    public void CustomAuthorizationAttribute_IsRebuiltAsSource() {
        // Arrange & Act
        var result = GeneratorHarness.Run(_customAuthorization);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        result.CompilationErrors.Should().BeEmpty();
        result.Source("ICustomRepository.Permissions.g.cs").Should().Contain("""new global::Demo.Custom.RequireAttribute(new string[] { "A", "B" }, (global::Demo.Custom.Level)(-1), typeof(int)) { Policy = "P" }""");
    }

    [Fact]
    public void MethodNameWithAcronym_IsSplitIntoWords() {
        // Arrange & Act
        var result = GeneratorHarness.Run(TestSources.Shared, TestSources.Server, _otherRepository);

        // Assert
        result.Source("NT.Blazor.Contracts.Server.g.cs").Should().Contain("WithName(endpoint, \"Export HTML Report\")");
    }

    [Fact]
    public void TwoContractsWithTheSameMethodName_ReportNTBC0007ForEach() {
        // Arrange & Act
        var result = GeneratorHarness.Run(TestSources.Shared, TestSources.Server, _otherRepository);

        // Assert: IMyRepository.GetAsync and IOtherRepository.GetAsync both become "Get"
        result.GeneratorDiagnostics.Count(d => d.Id == "NTBC0007" && d.GetMessage().Contains("'Get'")).Should().Be(2);
    }

    [Theory]
    [InlineData("[AuthorizeAttribute] on 'MyRepository'")]
    [InlineData("[AllowAnonymousAttribute] on 'MyRepository.CountAsync'")]
    public void ImplementationWithAuthorizationAttribute_ReportsNTBC0008(string expected) {
        // Arrange
        var server = TestSources.Server
            .Replace("[GenerateEndpoints]", "[GenerateEndpoints, Microsoft.AspNetCore.Authorization.Authorize]")
            .Replace("public Task<int> CountAsync", "[Microsoft.AspNetCore.Authorization.AllowAnonymous] public Task<int> CountAsync");

        // Act
        var result = GeneratorHarness.Run(TestSources.Shared, server);

        // Assert
        result.GeneratorDiagnostics.Should().ContainSingle(d => d.Id == "NTBC0008" && d.GetMessage().Contains(expected));
    }

    private static ClaimsPrincipal User(string name) => name switch {
        "anonymous" => TestHost.Anonymous,
        "admin" => TestHost.CreateUser("admin", "Admin"),
        _ => TestHost.CreateUser(name),
    };

    /// <summary>Calls one IMyRepository method through the registered decorator, as an interactive server component would.</summary>
    private static async Task CallThroughDecorator(string user, string method) {
        var contract = _assembly.Value.GetType("Demo.Shared.IMyRepository", throwOnError: true)!;
        object?[] args = method switch {
            "GetAsync" => [5, CancellationToken.None],
            "CountAsync" => ["abc"],
            "SaveAsync" => [Activator.CreateInstance(_assembly.Value.GetType("Demo.Shared.MyDto", throwOnError: true)!, 1, "x")],
            _ => [1],
        };

        await using var provider = TestHost.BuildServices(_assembly.Value, User(user));
        await using var scope = provider.CreateAsyncScope();
        await (Task)contract.GetMethod(method)!.Invoke(scope.ServiceProvider.GetRequiredService(contract), args)!;
    }
}