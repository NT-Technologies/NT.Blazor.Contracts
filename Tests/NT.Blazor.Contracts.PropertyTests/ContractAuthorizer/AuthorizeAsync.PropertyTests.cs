using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using System.Security.Claims;

namespace NT.Blazor.Contracts.PropertyTests.ContractAuthorizer;

/// <summary>
///     A call that doesn't go through HTTP is allowed or refused exactly as ASP.NET Core's own authorization middleware would allow or refuse a request with the same attributes, user and policies.
/// </summary>
public class AuthorizeAsyncPropertyTests {
    private static readonly string[] _roles = ["Reader", "Writer", "Admin"];

    private static readonly Gen<object> _metadata = Gen.Frequency<object>(
        (3, Gen.OneOf<string?>(null, "Reader", "Reader,Writer", "Admin").Select(roles => (object)new AuthorizeAttribute { Roles = roles })),
        (3, Gen.OneOf("CanWrite", "Nobody", "Anybody", "Missing").Select(policy => (object)new AuthorizeAttribute(policy))),
        (2, Gen.OneOf(_roles).Select(role => (object)new RequireAnyRoleAttribute(role))),
        (1, Gen.Const((object)new AllowAnonymousAttribute())),
        (1, Gen.Const(new object())));

    private static readonly Gen<ClaimsPrincipal> _user = Gen.Select(Gen.Bool, Gen.Shuffle(_roles, 0, 3), (signedIn, roles) =>
        new ClaimsPrincipal(new ClaimsIdentity(roles.Select(role => new Claim(ClaimTypes.Role, role)), signedIn ? "Test" : null)));

    private static readonly Gen<string?> _fallback = Gen.OneOf<string?>(null, "CanWrite", "Anybody", "SignedIn");

    [Fact]
    public async Task AnyAttributesUserAndPolicies_DecideAsTheAuthorizationMiddlewareDoes() =>
        // The middleware looks up policies before it sees [AllowAnonymous], so a missing one still throws there; here the call is allowed without asking
        await Gen.Select(_metadata.Array[0, 4].Where(m => !m.Any(x => x is IAllowAnonymous) || !m.Any(x => x is AuthorizeAttribute { Policy: "Missing" })), _user, _fallback, _fallback).SampleAsync(async (metadata, user, fallback, @default) => {
            // Arrange
            await using var services = Services(fallback, @default);

            // Act
            var decision = await Outcome(async () => (await Authorizer(services, user).AuthorizeAsync(metadata)).ToString());

            // Assert
            decision.Should().Be(await Outcome(() => MiddlewareAsync(services, metadata, user)));
        }, print: t => $"[{string.Join(", ", t.Item1.Select(Describe))}] user: {t.Item2.Identity!.IsAuthenticated} {string.Join(",", t.Item2.Claims.Select(c => c.Value))} fallback: {t.Item3} default: {t.Item4}");

    private static ServiceProvider Services(string? fallback, string? @default) {
        var services = new ServiceCollection().AddLogging().AddRouting();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, Recorder>();
        services.AddAuthorization(options => {
            options.AddPolicy("CanWrite", p => p.RequireRole("Writer"));
            options.AddPolicy("Nobody", p => p.RequireAssertion(_ => false));
            options.AddPolicy("Anybody", p => p.RequireAssertion(_ => true));
            options.AddPolicy("SignedIn", p => p.RequireAuthenticatedUser());
            options.FallbackPolicy = fallback is null ? null : options.GetPolicy(fallback);
            options.DefaultPolicy = @default is null ? options.DefaultPolicy : options.GetPolicy(@default)!;
        });
        services.AddAuthorizationPolicyEvaluator();
        return services.BuildServiceProvider();
    }

    private static ContractAuthorizer<object> Authorizer(IServiceProvider services, ClaimsPrincipal user) =>
        new(services.GetRequiredService<IAuthorizationPolicyProvider>(), services.GetRequiredService<IAuthorizationService>(), new SignedIn(user));

    /// <summary>What the middleware does with a request to an endpoint that has this metadata.</summary>
    private static async Task<string> MiddlewareAsync(IServiceProvider services, object[] metadata, ClaimsPrincipal user) {
        var context = new DefaultHttpContext { RequestServices = services, User = user };
        context.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(metadata), null));
        var middleware = new AuthorizationMiddleware(_ => Task.CompletedTask, services.GetRequiredService<IAuthorizationPolicyProvider>(), services, NullLogger<AuthorizationMiddleware>.Instance);

        await middleware.Invoke(context);

        return context.Items[typeof(Recorder)] as string ?? nameof(ContractAccess.Allowed);
    }

    /// <summary>The decision, or that a policy doesn't exist, which throws in both.</summary>
    private static async Task<string> Outcome(Func<Task<string>> decide) {
        try {
            return await decide();
        }
        catch (InvalidOperationException exception) when (exception.Message.Contains("'Missing'", StringComparison.Ordinal)) {
            return "Policy not found";
        }
    }

    private static string Describe(object metadata) => metadata is AuthorizeAttribute a ? $"Authorize({a.Policy}|{a.Roles})" : metadata.GetType().Name;

    private sealed class Recorder : IAuthorizationMiddlewareResultHandler {
        public Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult result) {
            context.Items[typeof(Recorder)] = (result.Succeeded ? ContractAccess.Allowed : result.Challenged ? ContractAccess.Unauthenticated : ContractAccess.Forbidden).ToString();
            return Task.CompletedTask;
        }
    }

    private sealed class SignedIn(ClaimsPrincipal _user) : AuthenticationStateProvider {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(_user));
    }
}