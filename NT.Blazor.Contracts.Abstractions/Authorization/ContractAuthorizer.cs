using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using System.Security.Claims;

namespace NT.Blazor.Contracts;

/// <summary>
///     Mirrors AuthorizationMiddleware for calls that don't go through HTTP: any <see cref="IAllowAnonymous" /> wins, otherwise all <see cref="IAuthorizeData" /> are combined, and with none the
///     fallback policy (if configured) applies.
/// </summary>
/// <remarks>
///     On the server, where <c>AddNTContracts()</c> registers <see cref="ContractUser" />, every check also sets it, whatever the method's rules, so the class sees the caller on every path. The
///     user comes from <see cref="ContractUser" /> when an HTTP request already set it, otherwise from <see cref="AuthenticationStateProvider" />.
/// </remarks>
public sealed class ContractAuthorizer<TContract>(IAuthorizationPolicyProvider _policyProvider, IAuthorizationService _authorizationService, AuthenticationStateProvider _authenticationStateProvider, ContractUser? _contractUser = null) : IContractAuthorizer<TContract> {

    public async Task<ContractAccess> AuthorizeAsync(IReadOnlyList<object> metadata) {
        var policy = await PolicyAsync(metadata).ConfigureAwait(false);

        if (policy is null) {
            // Still set ContractUser on the server; the client registers none, so it needs no user here
            if (_contractUser is not null) {
                await UserAsync().ConfigureAwait(false);
            }

            return ContractAccess.Allowed;
        }

        var user = await UserAsync().ConfigureAwait(false);
        var result = await _authorizationService.AuthorizeAsync(user, policy).ConfigureAwait(false);
        return result.Succeeded ? ContractAccess.Allowed
            : user.Identity?.IsAuthenticated == true ? ContractAccess.Forbidden
            : ContractAccess.Unauthenticated;
    }

    /// <summary>
    ///     The policy the method's metadata adds up to, or null when anyone may call it.
    /// </summary>
    private async Task<AuthorizationPolicy?> PolicyAsync(IReadOnlyList<object> metadata) {
        if (metadata.Any(m => m is IAllowAnonymous)) {
            return null;
        }

        var authorizeData = metadata.OfType<IAuthorizeData>().ToList();
        var policy = authorizeData.Count > 0
            ? await AuthorizationPolicy.CombineAsync(_policyProvider, authorizeData).ConfigureAwait(false)
            : await _policyProvider.GetFallbackPolicyAsync().ConfigureAwait(false);

        // Requirements an attribute carries itself (IAuthorizationRequirementData), as the authorization middleware adds them
        var requirements = metadata.OfType<IAuthorizationRequirementData>().SelectMany(data => data.GetRequirements()).ToList();
        if (requirements.Count == 0) {
            return policy;
        }

        var required = new AuthorizationPolicyBuilder().AddRequirements([.. requirements]).Build();
        return policy is null ? required : AuthorizationPolicy.Combine(policy, required);
    }

    private async Task<ClaimsPrincipal> UserAsync() {
        if (_contractUser is { IsFromRequest: true }) {
            return _contractUser.User;
        }

        ClaimsPrincipal user;
        try {
            user = (await _authenticationStateProvider.GetAuthenticationStateAsync().ConfigureAwait(false)).User;
        }
        catch (InvalidOperationException) {
            // ServerAuthenticationStateProvider outside a Blazor render, such as a call from a controller without UseNTContractUser(): no user, so the call fails closed
            user = new(new ClaimsIdentity());
        }

        _contractUser?.Set(user);
        return user;
    }
}