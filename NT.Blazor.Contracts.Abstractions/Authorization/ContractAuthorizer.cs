using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;

namespace NT.Blazor.Contracts;

/// <summary>
///     Mirrors AuthorizationMiddleware for calls that don't go through HTTP: any <see cref="IAllowAnonymous" /> wins, otherwise all <see cref="IAuthorizeData" /> are combined, and with none the
///     fallback policy (if configured) applies.
/// </summary>
public sealed class ContractAuthorizer<TContract>(IAuthorizationPolicyProvider _policyProvider, IAuthorizationService _authorizationService, AuthenticationStateProvider _authenticationStateProvider) : IContractAuthorizer<TContract> {

    public async Task<ContractAccess> AuthorizeAsync(IReadOnlyList<object> metadata) {
        if (metadata.Any(m => m is IAllowAnonymous)) {
            return ContractAccess.Allowed;
        }

        var authorizeData = metadata.OfType<IAuthorizeData>().ToList();
        var policy = authorizeData.Count > 0
            ? await AuthorizationPolicy.CombineAsync(_policyProvider, authorizeData).ConfigureAwait(false)
            : await _policyProvider.GetFallbackPolicyAsync().ConfigureAwait(false);

        // Requirements an attribute carries itself (IAuthorizationRequirementData), as the authorization middleware adds them
        var requirements = metadata.OfType<IAuthorizationRequirementData>().SelectMany(data => data.GetRequirements()).ToList();
        if (requirements.Count > 0) {
            var required = new AuthorizationPolicyBuilder().AddRequirements([.. requirements]).Build();
            policy = policy is null ? required : AuthorizationPolicy.Combine(policy, required);
        }
        if (policy is null) {
            return ContractAccess.Allowed;
        }

        var state = await _authenticationStateProvider.GetAuthenticationStateAsync().ConfigureAwait(false);
        var result = await _authorizationService.AuthorizeAsync(state.User, policy).ConfigureAwait(false);

        return result.Succeeded ? ContractAccess.Allowed
            : state.User.Identity?.IsAuthenticated == true ? ContractAccess.Forbidden
            : ContractAccess.Unauthenticated;
    }
}