using Microsoft.AspNetCore.Components.Authorization;
using System.Security.Claims;

namespace NT.Blazor.Contracts.Tests.ContractAuthorizer;

/// <summary>
///     A circuit's user, which changes when the user signs in or out, and how often it was asked for.
/// </summary>
internal sealed class ChangingAuthenticationStateProvider(ClaimsPrincipal user) : AuthenticationStateProvider {

    public ClaimsPrincipal User { get; set; } = user;

    public int Calls { get; private set; }

    public override Task<AuthenticationState> GetAuthenticationStateAsync() {
        Calls++;
        return Task.FromResult(new AuthenticationState(User));
    }
}