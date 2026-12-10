using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Claims;

namespace NT.Blazor.Contracts.Tests.ContractAuthorizer;

/// <summary>
///     A real DI container with the authorization services and a fixed user, the way ScenarioServer.InProcess builds one.
/// </summary>
internal static class AuthorizerHost {

    public static ClaimsPrincipal Anonymous => new(new ClaimsIdentity());

    public static ClaimsPrincipal SignedIn(params string[] roles) => new(new ClaimsIdentity(roles.Select(r => new Claim(ClaimTypes.Role, r)).Append(new Claim(ClaimTypes.Name, "ann")), "test"));

    /// <param name="configure">Authorization options (policies, fallback policy); none by default.</param>
    public static ServiceProvider Build(ClaimsPrincipal user, Action<AuthorizationOptions>? configure = null) {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorizationCore(options => configure?.Invoke(options));
        services.AddScoped<AuthenticationStateProvider>(_ => new FixedAuthenticationStateProvider(user));
        services.AddScoped<IContractAuthorizer<IOrders>, ContractAuthorizer<IOrders>>();
        return services.BuildServiceProvider();
    }

    public static IContractAuthorizer<IOrders> Authorizer(this IServiceProvider provider) => provider.GetRequiredService<IContractAuthorizer<IOrders>>();

    /// <summary>
    ///     The contract the authorizer is created for.
    /// </summary>
    internal interface IOrders;
}