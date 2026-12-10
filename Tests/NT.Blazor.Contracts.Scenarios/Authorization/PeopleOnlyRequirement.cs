using Microsoft.AspNetCore.Authorization;

namespace NT.Blazor.Contracts.Scenarios.Authorization;

/// <summary>
///     Met by any signed-in user who isn't a service account.
/// </summary>
public sealed class PeopleOnlyRequirement : AuthorizationHandler<PeopleOnlyRequirement>, IAuthorizationRequirement {

    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PeopleOnlyRequirement requirement) {
        if (context.User.Identity?.IsAuthenticated == true && !context.User.IsInRole(Policies.ServiceAccount)) {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}