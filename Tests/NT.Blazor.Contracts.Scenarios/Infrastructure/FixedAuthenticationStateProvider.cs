using Microsoft.AspNetCore.Components.Authorization;
using System.Security.Claims;

namespace NT.Blazor.Contracts.Scenarios.Infrastructure;

/// <summary>
///     The signed-in user for in-process calls, as interactive server rendering would supply it.
/// </summary>
public sealed class FixedAuthenticationStateProvider(ClaimsPrincipal _user) : AuthenticationStateProvider {

    public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(_user));
}