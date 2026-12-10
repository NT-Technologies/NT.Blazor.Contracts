using Microsoft.AspNetCore.Components.Authorization;
using System.Security.Claims;

namespace NT.Blazor.Contracts.Tests.ContractAuthorizer;

/// <summary>
///     The current user for in-process contract calls, as interactive server rendering would supply it.
/// </summary>
internal sealed class FixedAuthenticationStateProvider(ClaimsPrincipal _user) : AuthenticationStateProvider {

    public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(_user));
}