using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Text.Encodings.Web;

namespace NT.Blazor.Contracts.Scenarios.Infrastructure;

/// <summary>
///     Signs a request in as the user named in X-User, with a role claim per X-Role value.
/// </summary>
public sealed class HeaderAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder) {
    public const string RoleHeader = "X-Role";
    public const string SchemeName = "Header";
    public const string UserHeader = "X-User";

    public static ClaimsPrincipal CreateUser(string name, IEnumerable<string> roles) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.Name, name), .. roles.Select(role => new Claim(ClaimTypes.Role, role))], SchemeName));

    protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
        Task.FromResult(Request.Headers.TryGetValue(UserHeader, out var name)
            ? AuthenticateResult.Success(new AuthenticationTicket(CreateUser(name.ToString(), Request.Headers[RoleHeader].Select(role => role!)), SchemeName))
            : AuthenticateResult.NoResult());
}