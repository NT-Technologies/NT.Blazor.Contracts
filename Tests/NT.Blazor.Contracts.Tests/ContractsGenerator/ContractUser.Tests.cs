using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.Extensions.DependencyInjection;
using NT.Blazor.Contracts.Tests.Infrastructure;
using System.Reflection;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ContractsGenerator;

/// <summary>
///     IContractUser as a [GenerateEndpoints] class sees it: set by the generated endpoints, the authorization decorator and UseNTContractUser().
/// </summary>
public class ContractUserTests {
    private const string _callers = """
        namespace Demo.Callers
        {
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Authorization;
            using NT.Blazor.Contracts;

            [NTAuthorize(Policy = "Admin")]
            public interface IInnerRepository
            {
                [NTHttpGet("/api/inner")]
                Task<string> GetInnerAsync();
            }

            [NTAuthorize]
            public interface ICallerRepository
            {
                [NTHttpGet("/api/caller")]
                Task<string> GetNameAsync();

                [NTHttpGet("/api/caller/anonymous"), AllowAnonymous]
                Task<string> GetAnonymousNameAsync();

                [NTHttpGet("/api/caller/inner")]
                Task<string> GetInnerNameAsync();
            }

            [GenerateEndpoints]
            public class InnerRepository(IContractUser user) : IInnerRepository
            {
                public Task<string> GetInnerAsync() => Task.FromResult(user.User.Identity?.Name ?? "anonymous");
            }

            [GenerateEndpoints]
            public class CallerRepository(IContractUser user, IInnerRepository inner) : ICallerRepository
            {
                public Task<string> GetNameAsync() => Task.FromResult(Name());

                public Task<string> GetAnonymousNameAsync() => Task.FromResult(Name());

                public Task<string> GetInnerNameAsync() => inner.GetInnerAsync();

                private string Name() => user.User.Identity?.Name ?? "anonymous";
            }
        }
        """;

    private const string _callerContract = "Demo.Callers.ICallerRepository";

    private static readonly Lazy<Assembly> _assembly = new(() => GeneratorHarness.CompileAndLoad(_callers));

    [Fact]
    public async Task HttpCall_ClassSeesTheRequestUser() {
        // Arrange
        await using var app = await StartAsync();

        // Act
        var name = await TestHost.Client(app, "member").GetStringAsync("/api/caller", TestContext.Current.CancellationToken);

        // Assert
        name.Should().Be("member");
    }

    [Fact]
    public async Task HttpCallToAllowAnonymousMethod_ClassSeesTheRequestUser() {
        // Arrange
        await using var app = await StartAsync();

        // Act
        var name = await TestHost.Client(app, "member").GetStringAsync("/api/caller/anonymous", TestContext.Current.CancellationToken);

        // Assert
        name.Should().Be("member");
    }

    [Fact]
    public async Task NestedCallDuringHttpRequest_IsCheckedAndRunAsTheRequestUser() {
        // Arrange (AuthenticationStateProvider would throw here, and the inner contract needs the Admin policy)
        await using var app = await StartAsync();

        // Act
        var name = await TestHost.Client(app, "admin", "Admin").GetStringAsync("/api/caller/inner", TestContext.Current.CancellationToken);

        // Assert
        name.Should().Be("admin");
    }

    [Theory]
    [InlineData("GetNameAsync")]
    [InlineData("GetAnonymousNameAsync")]
    public async Task InProcessCall_ClassSeesTheProvidersUser(string method) {
        // Arrange
        await using var provider = TestHost.BuildServices(_assembly.Value, TestHost.CreateUser("member"));
        await using var scope = provider.CreateAsyncScope();

        // Act
        var name = await CallAsync(scope.ServiceProvider, _callerContract, method);

        // Assert
        name.Should().Be("member");
    }

    [Fact]
    public async Task ConcreteClassOutsideBothPaths_SeesAnAnonymousUser() {
        // Arrange
        await using var provider = TestHost.BuildServices(_assembly.Value, TestHost.CreateUser("member"));
        await using var scope = provider.CreateAsyncScope();

        // Act
        var name = await CallAsync(scope.ServiceProvider, "Demo.Callers.CallerRepository", "GetAnonymousNameAsync");

        // Assert
        name.Should().Be("anonymous");
    }

    [Fact]
    public async Task CallFromAnotherEndpointWithUseNTContractUser_SeesTheRequestUser() {
        // Arrange
        await using var app = await StartAsync(app => {
            GeneratorHarness.InvokeStatic(_assembly.Value, TestHost.ServerRegistration, "UseNTContractUser", app);
            MapOtherEndpoint(app);
        });

        // Act
        var name = await TestHost.Client(app, "member").GetStringAsync("/other", TestContext.Current.CancellationToken);

        // Assert
        name.Should().Be("member");
    }

    [Fact]
    public async Task CallFromAnotherEndpointWithoutUseNTContractUser_SeesAnAnonymousUser() {
        // Arrange
        await using var app = await StartAsync(MapOtherEndpoint);

        // Act
        var name = await TestHost.Client(app, "member").GetStringAsync("/other", TestContext.Current.CancellationToken);

        // Assert
        name.Should().Be("anonymous");
    }

    /// <summary>A Blazor Web App's server: its AuthenticationStateProvider throws outside a Blazor render.</summary>
    private static Task<WebApplication> StartAsync(Action<WebApplication>? pipeline = null) =>
        TestHost.StartAsync(_assembly.Value, services => services.AddScoped<AuthenticationStateProvider, ServerAuthenticationStateProvider>(), pipeline: pipeline);

    /// <summary>An endpoint outside the contracts, such as a controller, that calls the contract in-process.</summary>
    private static void MapOtherEndpoint(WebApplication app) =>
        app.MapGet("/other", (IServiceProvider services) => CallAsync(services, _callerContract, "GetAnonymousNameAsync"));

    private static Task<string> CallAsync(IServiceProvider services, string serviceType, string method) {
        var service = services.GetRequiredService(_assembly.Value.GetType(serviceType, throwOnError: true)!);
        return (Task<string>)_assembly.Value.GetType(_callerContract, throwOnError: true)!.GetMethod(method)!.Invoke(service, [])!;
    }
}