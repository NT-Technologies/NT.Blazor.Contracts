using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace NT.Blazor.Contracts.PropertyTests.ContractAuthorizer;

/// <summary>An attribute that carries its own requirement.</summary>
internal sealed class RequireAnyRoleAttribute(string _role) : Attribute, IAuthorizationRequirementData {
    public IEnumerable<IAuthorizationRequirement> GetRequirements() => [new RolesAuthorizationRequirement([_role])];
}