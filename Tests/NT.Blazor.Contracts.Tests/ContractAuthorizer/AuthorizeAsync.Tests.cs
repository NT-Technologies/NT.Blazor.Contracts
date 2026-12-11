using AwesomeAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Xunit;

namespace NT.Blazor.Contracts.Tests.ContractAuthorizer;

public class AuthorizeAsyncTests {

    private static readonly Action<AuthorizationOptions> _requireSignedIn = options => options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();

    [Fact]
    public async Task NoMetadataWithFallbackPolicy_AnonymousUser_IsUnauthenticated() {
        // Arrange
        await using var host = AuthorizerHost.Build(AuthorizerHost.Anonymous, _requireSignedIn);

        // Act
        var access = await host.Authorizer().AuthorizeAsync([]);

        // Assert
        access.Should().Be(ContractAccess.Unauthenticated);
    }

    [Fact]
    public async Task NoMetadataWithFallbackPolicy_SignedInUser_IsAllowed() {
        // Arrange
        await using var host = AuthorizerHost.Build(AuthorizerHost.SignedIn(), _requireSignedIn);

        // Act
        var access = await host.Authorizer().AuthorizeAsync([]);

        // Assert
        access.Should().Be(ContractAccess.Allowed);
    }

    [Fact]
    public async Task NoMetadataWithFallbackPolicy_SignedInUserFailingIt_IsForbidden() {
        // Arrange
        await using var host = AuthorizerHost.Build(AuthorizerHost.SignedIn("User"), options => options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireRole("Admin").Build());

        // Act
        var access = await host.Authorizer().AuthorizeAsync([]);

        // Assert
        access.Should().Be(ContractAccess.Forbidden);
    }

    [Fact]
    public async Task NoMetadataAndNoFallbackPolicy_AnonymousUser_IsAllowed() {
        // Arrange
        await using var host = AuthorizerHost.Build(AuthorizerHost.Anonymous);

        // Act
        var access = await host.Authorizer().AuthorizeAsync([]);

        // Assert
        access.Should().Be(ContractAccess.Allowed);
    }

    [Fact]
    public async Task AllowAnonymous_OverridesTheFallbackPolicy() {
        // Arrange
        await using var host = AuthorizerHost.Build(AuthorizerHost.Anonymous, _requireSignedIn);

        // Act
        var access = await host.Authorizer().AuthorizeAsync([new AllowAnonymousAttribute()]);

        // Assert
        access.Should().Be(ContractAccess.Allowed);
    }

    [Fact]
    public async Task AllowAnonymousAlongsideAuthorize_AllowAnonymousWins() {
        // Arrange
        await using var host = AuthorizerHost.Build(AuthorizerHost.Anonymous);

        // Act
        var access = await host.Authorizer().AuthorizeAsync([new NTAuthorizeAttribute(), new AllowAnonymousAttribute()]);

        // Assert
        access.Should().Be(ContractAccess.Allowed);
    }

    [Fact]
    public async Task Authorize_AnonymousUser_IsUnauthenticated() {
        // Arrange
        await using var host = AuthorizerHost.Build(AuthorizerHost.Anonymous);

        // Act
        var access = await host.Authorizer().AuthorizeAsync([new NTAuthorizeAttribute()]);

        // Assert
        access.Should().Be(ContractAccess.Unauthenticated);
    }

    [Fact]
    public async Task Authorize_SignedInUser_IsAllowed() {
        // Arrange
        await using var host = AuthorizerHost.Build(AuthorizerHost.SignedIn());

        // Act
        var access = await host.Authorizer().AuthorizeAsync([new NTAuthorizeAttribute()]);

        // Assert
        access.Should().Be(ContractAccess.Allowed);
    }

    [Fact]
    public async Task AuthorizeWithRole_SignedInUserWithoutIt_IsForbiddenNotUnauthenticated() {
        // Arrange
        await using var host = AuthorizerHost.Build(AuthorizerHost.SignedIn("User"));

        // Act
        var access = await host.Authorizer().AuthorizeAsync([new NTAuthorizeAttribute { Roles = "Admin" }]);

        // Assert
        access.Should().Be(ContractAccess.Forbidden);
    }

    [Fact]
    public async Task AuthorizeWithRole_SignedInUserWithIt_IsAllowed() {
        // Arrange
        await using var host = AuthorizerHost.Build(AuthorizerHost.SignedIn("Admin"));

        // Act
        var access = await host.Authorizer().AuthorizeAsync([new NTAuthorizeAttribute { Roles = "Admin" }]);

        // Assert
        access.Should().Be(ContractAccess.Allowed);
    }

    [Fact]
    public async Task AuthorizeWithNamedPolicy_UserFailingIt_IsForbidden() {
        // Arrange
        await using var host = AuthorizerHost.Build(AuthorizerHost.SignedIn("User"), options => options.AddPolicy("Staff", policy => policy.RequireRole("Staff")));

        // Act
        var access = await host.Authorizer().AuthorizeAsync([new NTAuthorizeAttribute("Staff")]);

        // Assert
        access.Should().Be(ContractAccess.Forbidden);
    }

    [Fact]
    public async Task AuthorizeWithNamedPolicy_UserMeetingIt_IsAllowed() {
        // Arrange
        await using var host = AuthorizerHost.Build(AuthorizerHost.SignedIn("Staff"), options => options.AddPolicy("Staff", policy => policy.RequireRole("Staff")));

        // Act
        var access = await host.Authorizer().AuthorizeAsync([new NTAuthorizeAttribute("Staff")]);

        // Assert
        access.Should().Be(ContractAccess.Allowed);
    }

    [Fact]
    public async Task InterfaceAndMethodAuthorize_AreCombinedSoBothMustPass() {
        // Arrange
        await using var host = AuthorizerHost.Build(AuthorizerHost.SignedIn("Reader"));
        object[] metadata = [new NTAuthorizeAttribute { Roles = "Reader" }, new NTAuthorizeAttribute { Roles = "Writer" }];

        // Act
        var access = await host.Authorizer().AuthorizeAsync(metadata);

        // Assert
        access.Should().Be(ContractAccess.Forbidden);
    }

    [Fact]
    public async Task InterfaceAndMethodAuthorize_UserMeetingBoth_IsAllowed() {
        // Arrange
        await using var host = AuthorizerHost.Build(AuthorizerHost.SignedIn("Reader", "Writer"));
        object[] metadata = [new NTAuthorizeAttribute { Roles = "Reader" }, new NTAuthorizeAttribute { Roles = "Writer" }];

        // Act
        var access = await host.Authorizer().AuthorizeAsync(metadata);

        // Assert
        access.Should().Be(ContractAccess.Allowed);
    }

    [Fact]
    public async Task AuthorizeMetadata_ReplacesTheFallbackPolicy() {
        // Arrange (the fallback needs Admin; the attribute only needs a signed-in user)
        await using var host = AuthorizerHost.Build(AuthorizerHost.SignedIn(), options => options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireRole("Admin").Build());

        // Act
        var access = await host.Authorizer().AuthorizeAsync([new NTAuthorizeAttribute()]);

        // Assert
        access.Should().Be(ContractAccess.Allowed);
    }

    [Fact]
    public async Task RequirementData_AnonymousUserWithoutAnyPolicy_IsUnauthenticated() {
        // Arrange
        await using var host = AuthorizerHost.Build(AuthorizerHost.Anonymous);

        // Act
        var access = await host.Authorizer().AuthorizeAsync([new SignedInRequirement()]);

        // Assert
        access.Should().Be(ContractAccess.Unauthenticated);
    }

    [Fact]
    public async Task RequirementData_SignedInUser_IsAllowed() {
        // Arrange
        await using var host = AuthorizerHost.Build(AuthorizerHost.SignedIn());

        // Act
        var access = await host.Authorizer().AuthorizeAsync([new SignedInRequirement()]);

        // Assert
        access.Should().Be(ContractAccess.Allowed);
    }

    [Fact]
    public async Task RequirementData_IsCombinedWithAttributePolicy() {
        // Arrange (the signed-in user passes the requirement but lacks the attribute's role)
        await using var host = AuthorizerHost.Build(AuthorizerHost.SignedIn("User"));
        object[] metadata = [new NTAuthorizeAttribute { Roles = "Admin" }, new SignedInRequirement()];

        // Act
        var access = await host.Authorizer().AuthorizeAsync(metadata);

        // Assert
        access.Should().Be(ContractAccess.Forbidden);
    }

    [Fact]
    public async Task ServerCall_SetsContractUserToTheProvidersUser() {
        // Arrange
        var user = AuthorizerHost.SignedIn();
        await using var host = AuthorizerHost.BuildServer(new ChangingAuthenticationStateProvider(user));

        // Act
        await host.Authorizer().AuthorizeAsync([new NTAuthorizeAttribute()]);

        // Assert
        host.ContractUser().User.Should().BeSameAs(user);
    }

    [Fact]
    public async Task ServerCallToAllowAnonymousMethod_StillSetsContractUser() {
        // Arrange
        var user = AuthorizerHost.SignedIn();
        await using var host = AuthorizerHost.BuildServer(new ChangingAuthenticationStateProvider(user), _requireSignedIn);

        // Act
        await host.Authorizer().AuthorizeAsync([new AllowAnonymousAttribute()]);

        // Assert
        host.ContractUser().User.Should().BeSameAs(user);
    }

    [Fact]
    public async Task AuthenticationStateChanged_NextCallSetsTheNewUser() {
        // Arrange (a circuit whose user signs in after the first call)
        var circuit = new ChangingAuthenticationStateProvider(AuthorizerHost.Anonymous);
        await using var host = AuthorizerHost.BuildServer(circuit);
        await host.Authorizer().AuthorizeAsync([]);
        var signedIn = AuthorizerHost.SignedIn();
        circuit.User = signedIn;

        // Act
        await host.Authorizer().AuthorizeAsync([]);

        // Assert
        host.ContractUser().User.Should().BeSameAs(signedIn);
    }

    [Fact]
    public async Task UserSetByRequest_IsCheckedAgainstThePolicy() {
        // Arrange (the provider's user would fail the role)
        await using var host = AuthorizerHost.BuildServer(new ChangingAuthenticationStateProvider(AuthorizerHost.Anonymous));
        host.ContractUser().SetFromRequest(AuthorizerHost.SignedIn("Admin"));

        // Act
        var access = await host.Authorizer().AuthorizeAsync([new NTAuthorizeAttribute { Roles = "Admin" }]);

        // Assert
        access.Should().Be(ContractAccess.Allowed);
    }

    [Fact]
    public async Task UserSetByRequest_DoesNotAskTheProvider() {
        // Arrange
        var provider = new ChangingAuthenticationStateProvider(AuthorizerHost.Anonymous);
        await using var host = AuthorizerHost.BuildServer(provider);
        host.ContractUser().SetFromRequest(AuthorizerHost.SignedIn());

        // Act
        await host.Authorizer().AuthorizeAsync([new NTAuthorizeAttribute()]);

        // Assert
        provider.Calls.Should().Be(0);
    }

    [Fact]
    public async Task ProviderOutsideABlazorRender_ChecksAnAnonymousUser() {
        // Arrange (ServerAuthenticationStateProvider throws until Blazor sets its state, as in a controller's request)
        await using var host = AuthorizerHost.BuildServer(new ServerAuthenticationStateProvider());

        // Act
        var access = await host.Authorizer().AuthorizeAsync([new NTAuthorizeAttribute()]);

        // Assert
        access.Should().Be(ContractAccess.Unauthenticated);
    }

    [Fact]
    public async Task NoContractUserAndNoRules_DoesNotAskTheProvider() {
        // Arrange (the client registers no ContractUser)
        var provider = new ChangingAuthenticationStateProvider(AuthorizerHost.Anonymous);
        await using var host = AuthorizerHost.Build(provider, server: false);

        // Act
        await host.Authorizer().AuthorizeAsync([new AllowAnonymousAttribute()]);

        // Assert
        provider.Calls.Should().Be(0);
    }

    private sealed class SignedInRequirement : IAuthorizationRequirementData {
        public IEnumerable<IAuthorizationRequirement> GetRequirements() {
            yield return new Microsoft.AspNetCore.Authorization.Infrastructure.DenyAnonymousAuthorizationRequirement();
        }
    }
}