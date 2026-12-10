using AwesomeAssertions;
using Microsoft.AspNetCore.Authorization;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ContractAuthorizer;

public class EnsureAuthorizedAsyncTests {

    private const string _unauthenticated = "Authentication is required to perform this operation.";
    private const string _forbidden = "The current user is not authorized to perform this operation.";

    [Fact]
    public async Task Allowed_Completes() {
        // Arrange
        await using var host = AuthorizerHost.Build(AuthorizerHost.SignedIn("Admin"));

        // Act
        var act = () => host.Authorizer().EnsureAuthorizedAsync([new NTAuthorizeAttribute { Roles = "Admin" }]);

        // Assert
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task AnonymousUser_ThrowsTheAuthenticationRequiredMessage() {
        // Arrange
        await using var host = AuthorizerHost.Build(AuthorizerHost.Anonymous);

        // Act
        var act = () => host.Authorizer().EnsureAuthorizedAsync([new NTAuthorizeAttribute()]);

        // Assert
        (await act.Should().ThrowAsync<UnauthorizedAccessException>()).WithMessage(_unauthenticated);
    }

    [Fact]
    public async Task SignedInUserFailingTheRules_ThrowsTheNotAuthorizedMessage() {
        // Arrange
        await using var host = AuthorizerHost.Build(AuthorizerHost.SignedIn("User"));

        // Act
        var act = () => host.Authorizer().EnsureAuthorizedAsync([new NTAuthorizeAttribute { Roles = "Admin" }]);

        // Assert
        (await act.Should().ThrowAsync<UnauthorizedAccessException>()).WithMessage(_forbidden);
    }

    [Fact]
    public async Task AllowAnonymous_Completes() {
        // Arrange
        await using var host = AuthorizerHost.Build(AuthorizerHost.Anonymous, options => options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        // Act
        var act = () => host.Authorizer().EnsureAuthorizedAsync([new AllowAnonymousAttribute()]);

        // Assert
        await act.Should().NotThrowAsync();
    }
}