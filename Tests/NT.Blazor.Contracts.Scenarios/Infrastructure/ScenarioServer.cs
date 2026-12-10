using Asp.Versioning;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using NT.Blazor.Contracts.Scenarios.Authorization;
using System.Security.Claims;
using System.Threading.RateLimiting;

namespace NT.Blazor.Contracts.Scenarios.Infrastructure;

/// <summary>
///     The generated endpoints in a TestServer, configured as a typical app: header sign-in, a policy per permission, API versioning, a rate limit policy and feature flags.
/// </summary>
public class ScenarioServer : IAsyncLifetime {
    public const string DisabledFeature = "DisabledFeature";
    public const string EnabledFeature = "EnabledFeature";

    /// <summary>One call per request path an hour, so a test keeps its limit to itself by calling a path no other test does.</summary>
    public const string OnePerPath = "OnePerPath";

    private static readonly string[] _policies = [Policies.CanRead, Policies.CanWrite];
    private WebApplication? _app;

    public ScenarioLog Log { get; } = new();

    /// <summary>
    ///     Whether the app registers and applies antiforgery, as every Blazor Web App does.
    /// </summary>
    protected virtual bool UseAntiforgery => true;

    /// <summary>
    ///     Whether the app calls UseAntiforgery() once it has registered antiforgery services.
    /// </summary>
    protected virtual bool CallsUseAntiforgery => UseAntiforgery;

    /// <summary>
    ///     An HttpClient for the server, signed in as <paramref name="user" /> with <paramref name="roles" /> (policies are roles of the same name), or anonymous. Like a Blazor Web App's
    ///     WebAssembly client, it carries the antiforgery cookie and adds the page's token to forms through <see cref="ContractAntiforgeryHandler" />.
    /// </summary>
    public HttpClient Client(string? user = null, params string[] roles) {
        var app = _app!;
        var server = app.GetTestServer();
        var tokens = app.Services.GetRequiredService<IAntiforgery>().GetTokens(new DefaultHttpContext {
            RequestServices = app.Services,
            User = user is null ? new ClaimsPrincipal(new ClaimsIdentity()) : HeaderAuthenticationHandler.CreateUser(user, roles),
        });
        var page = new FixedAntiforgeryStateProvider(new AntiforgeryRequestToken(tokens.RequestToken!, tokens.FormFieldName));
        var client = new HttpClient(new ContractAntiforgeryHandler(page) { InnerHandler = server.CreateHandler() }) { BaseAddress = server.BaseAddress };
        client.DefaultRequestHeaders.Add("Cookie", $"{app.Services.GetRequiredService<IOptions<AntiforgeryOptions>>().Value.Cookie.Name}={tokens.CookieToken}");
        return SignIn(client, user, roles);
    }

    /// <summary>
    ///     An HttpClient without the antiforgery cookie or token.
    /// </summary>
    public HttpClient ClientWithoutToken(string? user = null, params string[] roles) => SignIn(_app!.GetTestClient(), user, roles);

    public async ValueTask DisposeAsync() {
        if (_app is not null) {
            await _app.DisposeAsync();
        }
    }

    /// <summary>
    ///     The endpoints MapNTContracts registered, with their metadata.
    /// </summary>
    public IReadOnlyList<Endpoint> Endpoints => _app!.Services.GetRequiredService<EndpointDataSource>().Endpoints;

    /// <summary>
    ///     Services for in-process calls through the authorization decorator, as interactive server rendering makes them.
    /// </summary>
    public ServiceProvider InProcess(string user, params string[] roles) {
        var services = new ServiceCollection();
        AddServices(services);
        services.AddScoped<AuthenticationStateProvider>(_ => new FixedAuthenticationStateProvider(HeaderAuthenticationHandler.CreateUser(user, roles)));
        return services.BuildServiceProvider();
    }

    public async ValueTask InitializeAsync() {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddAuthentication(HeaderAuthenticationHandler.SchemeName).AddScheme<AuthenticationSchemeOptions, HeaderAuthenticationHandler>(HeaderAuthenticationHandler.SchemeName, null);
        builder.Services.AddApiVersioning(options => options.ApiVersionReader = new UrlSegmentApiVersionReader());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { [$"FeatureManagement:{EnabledFeature}"] = "true", [$"FeatureManagement:{DisabledFeature}"] = "false" });
        builder.Services.AddFeatureManagement();
        builder.Services.AddRateLimiter(options => {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(OnePerPath, context => RateLimitPartition.GetFixedWindowLimiter(context.Request.Path.Value ?? "", _ => new FixedWindowRateLimiterOptions { PermitLimit = 1, Window = TimeSpan.FromHours(1) }));
        });
        if (UseAntiforgery) {
            builder.Services.AddAntiforgery();
        }

        AddServices(builder.Services);

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.UseRateLimiter();
        if (CallsUseAntiforgery) {
            _app.UseAntiforgery();
        }

        NTContractsServerExtensions.MapNTContracts(_app);
        await _app.StartAsync();
    }

    private static HttpClient SignIn(HttpClient client, string? user, string[] roles) {
        if (user is not null) {
            client.DefaultRequestHeaders.Add(HeaderAuthenticationHandler.UserHeader, user);
            client.DefaultRequestHeaders.Add(HeaderAuthenticationHandler.RoleHeader, roles);
        }

        return client;
    }

    private void AddServices(IServiceCollection services) {
        services.AddLogging();
        services.AddAuthorization(options => {
            foreach (var policy in _policies) {
                options.AddPolicy(policy, p => p.RequireRole(policy));
            }
        });
        services.AddSingleton(Log);
        NTContractsServerExtensions.AddNTContracts(services);
    }
}