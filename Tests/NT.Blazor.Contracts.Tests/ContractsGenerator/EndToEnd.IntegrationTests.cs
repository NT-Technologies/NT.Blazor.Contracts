using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using NT.Blazor.Contracts.Tests.Infrastructure;
using NTResult;
using System.Net;
using System.Reflection;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ContractsGenerator;

/// <summary>
///     The generated client calling the generated endpoints, as WebAssembly would, plus the decorator for in-process calls.
/// </summary>
public class EndToEndIntegrationTests {
    private static readonly Lazy<Assembly> _repository = new(() => GeneratorHarness.CompileAndLoad(TestSources.Shared, TestSources.Server, TestSources.Client));
    private static readonly Lazy<Assembly> _results = new(() => GeneratorHarness.CompileAndLoad(TestSources.Results));
    private static readonly Lazy<Assembly> _versions = new(() => GeneratorHarness.CompileAndLoad(TestSources.Versions));

    private const string _odd = """
        [assembly: NT.Blazor.Contracts.ContractConverters(typeof(Demo.Odd.First), typeof(Demo.Odd.Second))]
        namespace Demo.Odd
        {
            using System.Threading.Tasks;
            using NT.Blazor.Contracts;
            using NTResult;

            public static class First
            {
                public static Task<INTResult<T>> Convert<T>(Task<IContractResponse<T>> response) => throw null!;
            }

            public static class Second
            {
                public static Task<INTResult<T>> Convert<T>(Task<IContractResponse<T>> response) => throw null!;
            }

            [NTApiVersion(1.0)]
            public interface IOdd
            {
                [NTHttpGet("/odd")] Task<INTResult<int>> GetAsync();
                [NTHttpGet("/v{version:apiVersion}/odd"), NTApiVersionNeutral] Task<int> NeutralAsync();
            }

            [GenerateHttpClient]
            public partial class Odd : IOdd
            {
            }
        }
        """;

    // ---- API versions ----

    [Theory]
    [InlineData("/api/v2.0/things")]                  // version segment
    [InlineData("/api/things/count?api-version=2.0")] // query string
    [InlineData("/api/things/legacy?api-version=1.0")] // [MapToApiVersion] beats the contract's highest
    [InlineData("/api/things/health")]                // version-neutral: no version at all
    public void VersionedMethod_SendsTheHighestVersionItSupports(string url) {
        // Arrange & Act
        var client = GeneratorHarness.Run(TestSources.Versions).Source("ThingClient.HttpClient.g.cs");

        // Assert
        client.Should().Contain($"Request(__client, \"GET\", \"{url}\",");
    }

    [Theory]
    [InlineData("ListAsync", "list")]
    [InlineData("CountAsync", 2)]
    [InlineData("LegacyAsync", "legacy")]
    [InlineData("HealthAsync", "ok")]
    public async Task VersionedClientCall_IsAcceptedByTheServer(string method, object expected) {
        // Arrange
        await using var app = await StartVersionsAsync();
        var client = Activator.CreateInstance(_versions.Value.GetType("Demo.Versions.ThingClient", throwOnError: true)!, TestHost.Client(app, "ann"))!;

        // Act
        var result = await (dynamic)client.GetType().GetMethod(method)!.Invoke(client, [])!;

        // Assert
        ((object)result).Should().Be(expected);
    }

    [Theory]
    [InlineData("/api/things/count")]                  // the version is required
    [InlineData("/api/things/legacy?api-version=2.0")] // only 1.0 maps to legacy
    public async Task RequestWithoutASupportedVersion_IsABadRequest(string url) {
        // Arrange
        await using var app = await StartVersionsAsync();

        // Act
        using var response = await TestHost.Client(app, "ann").GetAsync(url, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task RequestWithAnOlderSupportedVersion_Succeeds() {
        // Arrange
        await using var app = await StartVersionsAsync();

        // Act
        using var response = await TestHost.Client(app, "ann").GetAsync("/api/v1.0/things", TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("/api/v1.0/things")]
    [InlineData("/api/things/health")]
    public async Task ConventionOnMapNTContracts_ReachesVersionedEndpoints(string url) {
        // Arrange: the app adds RequireAuthorization to what MapNTContracts returns
        await using var app = await StartVersionsAsync();

        // Act
        using var response = await TestHost.Client(app).GetAsync(url, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ---- Result converters ----

    [Theory]
    [InlineData("ProducesResponseTypeAttribute(typeof(global::Demo.Results.Item), 200, \"application/json\")")]
    [InlineData("ProducesResponseTypeAttribute(204)")]
    public void ResultEndpoint_DeclaresTheResponseTypesOfItsValue(string metadata) {
        // Arrange & Act
        var server = GeneratorHarness.Run(TestSources.Results).Source("NT.Blazor.Contracts.Server.g.cs");

        // Assert
        server.Should().Contain(metadata);
    }

    [Fact]
    public async Task SuccessfulResult_ArrivesAsASuccessfulResultWithTheValue() {
        // Arrange
        await using var app = await TestHost.StartAsync(_results.Value);

        // Act: the server sends the bare value, which the client turns back into a result
        INTResult found = await ResultsClient(app).GetAsync(1);

        // Assert
        found.IsSuccessful.Should().BeTrue();
        ((string?)((dynamic)Value(found)!).Name).Should().Be("item 1");
    }

    [Fact]
    public async Task FailedResult_ArrivesAsAFailedResult() {
        // Arrange
        await using var app = await TestHost.StartAsync(_results.Value);

        // Act
        INTResult missing = await ResultsClient(app).GetAsync(0);

        // Assert
        missing.HasFailed.Should().BeTrue();
    }

    [Fact]
    public async Task UnauthorizedResponse_ArrivesAsAFailedResultNotAnException() {
        // Arrange
        await using var app = await TestHost.StartAsync(_results.Value);

        // Act
        INTResult denied = await ResultsClient(app).DeleteAsync(1);

        // Assert
        denied.Error.Should().BeOfType<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task ForbiddenResponse_ArrivesAsAFailedResultNotAnException() {
        // Arrange
        await using var app = await TestHost.StartAsync(_results.Value);

        // Act
        INTResult denied = await ResultsClient(app, "member").SaveAsync((dynamic)ResultItem("x"));

        // Assert
        denied.Error.Should().BeOfType<NTResult.Exceptions.ForbiddenException>();
    }

    [Fact]
    public async Task AllowedValueResult_ArrivesAsASuccessfulResult() {
        // Arrange
        await using var app = await TestHost.StartAsync(_results.Value);

        // Act
        INTResult saved = await ResultsClient(app, "admin", "Admin").SaveAsync((dynamic)ResultItem("x"));

        // Assert
        saved.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public async Task AllowedResultWithoutValue_ArrivesAsASuccessfulResult() {
        // Arrange
        await using var app = await TestHost.StartAsync(_results.Value);

        // Act
        INTResult deleted = await ResultsClient(app, "member").DeleteAsync(1);

        // Assert
        deleted.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public async Task PlainValueTaskBesideConverters_ArrivesAsTheValue() {
        // Arrange
        await using var app = await TestHost.StartAsync(_results.Value);

        // Act
        int count = await ResultsClient(app, "member").CountAsync();

        // Assert
        count.Should().Be(7);
    }

    [Fact]
    public async Task DecoratorCallDenied_ReturnsAFailedResultInsteadOfThrowing() {
        // Arrange: in-process, as an interactive server component calls it
        await using var provider = TestHost.BuildServices(_results.Value, TestHost.CreateUser("member"));
        await using var scope = provider.CreateAsyncScope();
        dynamic repository = scope.ServiceProvider.GetRequiredService(_results.Value.GetType("Demo.Results.IItemRepository", throwOnError: true)!);

        // Act
        INTResult denied = await repository.SaveAsync((dynamic)ResultItem("x"));

        // Assert
        denied.Error.Should().BeOfType<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task DecoratorCallAllowed_ReturnsTheImplementationResult() {
        // Arrange
        await using var provider = TestHost.BuildServices(_results.Value, TestHost.CreateUser("member"));
        await using var scope = provider.CreateAsyncScope();
        dynamic repository = scope.ServiceProvider.GetRequiredService(_results.Value.GetType("Demo.Results.IItemRepository", throwOnError: true)!);

        // Act
        INTResult deleted = await repository.DeleteAsync(1);

        // Assert
        deleted.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void AmbiguousConverters_ReportNTBC0011() {
        // Arrange & Act
        var result = GeneratorHarness.Run(_odd);

        // Assert
        result.GeneratorDiagnostics.Should().Contain(d => d.Id == "NTBC0011" && d.GetMessage().Contains("IOdd.GetAsync"));
    }

    [Fact]
    public void VersionNeutralMethodWithVersionSegment_ReportsNTBC0013() {
        // Arrange & Act
        var result = GeneratorHarness.Run(_odd);

        // Assert
        result.GeneratorDiagnostics.Should().Contain(d => d.Id == "NTBC0013" && d.GetMessage().Contains("IOdd.NeutralAsync"));
    }

    // ---- Client and endpoints for IMyRepository ----

    [Fact]
    public async Task RouteParameter_ReachesTheEndpoint() {
        // Arrange
        await using var app = await TestHost.StartAsync(_repository.Value);

        // Act
        var item = await RepositoryClient(app).GetAsync(5, CancellationToken.None);

        // Assert
        ((int)item.Id).Should().Be(5);
    }

    [Fact]
    public async Task AnonymousCallToSignedInMethod_ThrowsUnauthorizedAccess() {
        // Arrange
        await using var app = await TestHost.StartAsync(_repository.Value);

        // Act
        var act = () => (Task)RepositoryClient(app).CountAsync("abc");

        // Assert
        await act.Should().ThrowExactlyAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task AliasedQueryParameter_ReachesTheEndpoint() {
        // Arrange
        await using var app = await TestHost.StartAsync(_repository.Value);

        // Act
        int count = await RepositoryClient(app, "member").CountAsync("abc");

        // Assert
        count.Should().Be(3);
    }

    [Fact]
    public async Task QueryObject_ReachesTheEndpoint() {
        // Arrange
        await using var app = await TestHost.StartAsync(_repository.Value);

        // Act
        var items = await RepositoryClient(app, "member").SearchAsync((dynamic)Search());

        // Assert
        ((string)items[0].Name).Should().Be("abc");
    }

    [Fact]
    public async Task QueryVerb_SendsTheObjectAsItsBody() {
        // Arrange
        await using var app = await TestHost.StartAsync(_repository.Value);

        // Act
        var items = await RepositoryClient(app, "member").FindAsync((dynamic)Search());

        // Assert
        ((string)items[0].Name).Should().Be("found abc");
    }

    [Fact]
    public async Task OwnImplementation_SendsThroughTheTransport() {
        // Arrange
        await using var app = await TestHost.StartAsync(_repository.Value);

        // Act: the client's own SaveAsync trims the name before sending
        var saved = await RepositoryClient(app, "admin", "Admin").SaveAsync((dynamic)Dto(" x "));

        // Assert
        ((string)saved.Name).Should().Be("x");
    }

    [Fact]
    public async Task OwnImplementationDeniedByPolicy_ThrowsUnauthorizedAccess() {
        // Arrange
        await using var app = await TestHost.StartAsync(_repository.Value);

        // Act
        var act = () => (Task)RepositoryClient(app, "member").SaveAsync((dynamic)Dto(" x "));

        // Assert
        await act.Should().ThrowExactlyAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task ExcludedEndpoint_SurfacesTheResponseStatus() {
        // Arrange: [ExcludeEndpoint] leaves only GET mapped on that route
        await using var app = await TestHost.StartAsync(_repository.Value);

        // Act
        var act = () => (Task)RepositoryClient(app, "admin", "Admin").DeleteAsync(1);

        // Assert
        (await act.Should().ThrowExactlyAsync<ContractException>()).Which.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
    }

    private static Task<WebApplication> StartVersionsAsync() =>
        TestHost.StartAsync(_versions.Value, services => services.AddApiVersioning(), endpoints => endpoints.RequireAuthorization());

    private static dynamic ResultsClient(WebApplication app, string? user = null, string? role = null) =>
        Activator.CreateInstance(_results.Value.GetType("Demo.Results.ItemClient", throwOnError: true)!, TestHost.Client(app, user, role))!;

    private static object ResultItem(string name) => Activator.CreateInstance(_results.Value.GetType("Demo.Results.Item", throwOnError: true)!, 1, name)!;

    private static dynamic RepositoryClient(WebApplication app, string? user = null, string? role = null) =>
        Activator.CreateInstance(_repository.Value.GetType("Demo.Client.MyRepository", throwOnError: true)!, TestHost.Client(app, user, role))!;

    private static object Dto(string name) => Activator.CreateInstance(_repository.Value.GetType("Demo.Shared.MyDto", throwOnError: true)!, 1, name)!;

    private static object Search() => Activator.CreateInstance(_repository.Value.GetType("Demo.Shared.Search", throwOnError: true)!, "abc", 2)!;

    /// <summary>
    ///     INTResult&lt;T&gt;.Value of a result whose T is only known at run time.
    /// </summary>
    private static object? Value(INTResult result) =>
        result.GetType().GetInterfaces().Single(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(INTResult<>)).GetProperty("Value")!.GetValue(result);
}