using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Reflection;
using System.Security.Claims;
using System.Text.Encodings.Web;

namespace NT.Blazor.Contracts.Tests.Infrastructure;

/// <summary>
///     Runs generated server code in a TestServer, with users chosen per request through X-User / X-Role headers.
/// </summary>
internal static class TestHost {
    public static ClaimsPrincipal Anonymous => new(new ClaimsIdentity());
    public const string ServerRegistration = "NT.Blazor.Contracts.NTContractsServerExtensions";

    /// <summary>
    ///     Services for in-process calls (the authorization decorator), with a fixed signed-in user.
    /// </summary>
    public static ServiceProvider BuildServices(Assembly assembly, ClaimsPrincipal user) {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorization(o => o.AddPolicy("Admin", p => p.RequireRole("Admin")));
        services.AddScoped<AuthenticationStateProvider>(_ => new FixedAuthenticationStateProvider(user));
        GeneratorHarness.InvokeStatic(assembly, ServerRegistration, "AddNTContracts", services);
        return services.BuildServiceProvider();
    }

    /// <summary>
    ///     An HttpClient for the test server that signs every request in as the given user.
    /// </summary>
    public static HttpClient Client(WebApplication app, string? user = null, string? role = null) {
        var client = app.GetTestClient();
        if (user is not null) {
            client.DefaultRequestHeaders.Add("X-User", user);
        }

        if (role is not null) {
            client.DefaultRequestHeaders.Add("X-Role", role);
        }

        return client;
    }

    public static ClaimsPrincipal CreateUser(string name, string? role = null) {
        var claims = new List<Claim> { new(ClaimTypes.Name, name) };
        if (role is not null) {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
    }

    /// <param name="conventions">Applied to what MapNTContracts returns.</param>
    /// <param name="pipeline">Adds middleware and endpoints after UseAuthorization().</param>
    public static async Task<WebApplication> StartAsync(Assembly assembly, Action<IServiceCollection>? configure = null, Action<IEndpointConventionBuilder>? conventions = null, Action<WebApplication>? pipeline = null) {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, HeaderAuthenticationHandler>("Test", _ => { });
        builder.Services.AddAuthorization(o => o.AddPolicy("Admin", p => p.RequireRole("Admin")));
        configure?.Invoke(builder.Services);
        GeneratorHarness.InvokeStatic(assembly, ServerRegistration, "AddNTContracts", builder.Services);

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        pipeline?.Invoke(app);
        var endpoints = (IEndpointConventionBuilder)GeneratorHarness.InvokeStatic(assembly, ServerRegistration, "MapNTContracts", app)!;
        conventions?.Invoke(endpoints);
        await app.StartAsync();
        return app;
    }

    private sealed class FixedAuthenticationStateProvider(ClaimsPrincipal _user) : AuthenticationStateProvider {

        public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
            Task.FromResult(new AuthenticationState(_user));
    }

    private sealed class HeaderAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder) {

        protected override Task<AuthenticateResult> HandleAuthenticateAsync() {
            if (!Request.Headers.TryGetValue("X-User", out var name)) {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var principal = CreateUser(name.ToString(), Request.Headers.TryGetValue("X-Role", out var role) ? role.ToString() : null);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }
}