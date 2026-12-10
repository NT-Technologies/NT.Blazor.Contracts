using Microsoft.AspNetCore.Authorization;

namespace NT.Blazor.Contracts.Scenarios.Authorization;

/// <summary>
///     An [Authorize] that carries its own requirement (IAuthorizationRequirementData) instead of naming a policy.
/// </summary>
[AttributeUsage(AttributeTargets.Interface | AttributeTargets.Class | AttributeTargets.Method)]
public sealed class PeopleOnlyAttribute : AuthorizeAttribute, IAuthorizationRequirementData {

    public IEnumerable<IAuthorizationRequirement> GetRequirements() => [new PeopleOnlyRequirement()];
}